using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Models.Documentos;
using SistemaDocumentos.Api.Services.Documentos;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Exportaciones;

public sealed record ExportRow(int Row, string Result, string? Error, long? DocumentId,
    IReadOnlyDictionary<string, string?> Values, DocumentoBusquedaDto? Document);
public sealed record LoteExportSnapshot(Guid Id, string State, DateTime CreatedUtc, string Template,
    int Version, string User, string Type, string Institution, IReadOnlyList<ExportRow> Rows,
    IReadOnlyList<string> Variables)
{
    public bool Partial => Rows.Any(x => x.Document is null);
    public bool Stable => State is not ("Preparado" or "Procesando" or "Pausado") && Rows.All(x => x.Result != "Procesando");

    public static async Task<LoteExportSnapshot> ReadAsync(Guid id, ApplicationDbContext db, LotesService lots,
        ConsultaDocumentalService queries, ExportOptions options, CancellationToken ct)
    {
        // Exactamente la autorización de propietario vigente (incluye Administrador).
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
        var lot = await lots.ReadOwnedAsync(id, ct);
        if (lot.Detalles.Count > options.MaxRows) throw PlantillasApiException.BadRequest("El lote supera el límite configurado de exportación.");
        var ids = lot.Detalles.Where(x => x.DocumentoId.HasValue).Select(x => x.DocumentoId!.Value).ToList();
        var docs = await queries.Project(queries.Base.Where(x => ids.Contains(x.Id))).ToListAsync(ct);
        await queries.CompleteAsync(docs, ct);
        var byId = docs.ToDictionary(x => x.Id);
        var header = await db.Lotes.Where(x => x.Id == id).Select(x => new {
            Template = x.PublicacionPlantilla.PlantillaVersion.Plantilla.Nombre,
            Version = x.PublicacionPlantilla.PlantillaVersion.Numero,
            VersionId = x.PublicacionPlantilla.PlantillaVersionId,
            User = x.CreadoPorUsuario.Email ?? "Cuenta histórica",
            Type = x.PublicacionPlantilla.TipoDocumentoVersion.Nombre,
            Institution = x.PublicacionPlantilla.PlantillaVersion.InstitucionVersion.Nombre
        }).SingleAsync(ct);
        var variables = await db.PlantillaVariables.Where(x => x.PlantillaVersionId == header.VersionId)
            .Where(x => x.Variable.Tipo == Models.Plantillas.TipoVariable.Texto || x.Variable.Tipo == Models.Plantillas.TipoVariable.Numero || x.Variable.Tipo == Models.Plantillas.TipoVariable.Fecha || x.Variable.Tipo == Models.Plantillas.TipoVariable.Booleano)
            .OrderBy(x => x.Variable.Clave).Select(x => x.Variable.Clave).ToListAsync(ct);
        variables = variables.Where(x => !new[] { "QR", "FOLIO", "NUMERO_DOCUMENTO", "INSTITUCION", "TIPO_DOCUMENTO", "SIGLAS_INSTITUCION" }.Contains(x.ToUpperInvariant())).Take(50).ToList();
        var actual = await db.DocumentoDatos.AsNoTracking().Where(x => ids.Contains(x.DocumentoId) && variables.Contains(x.Variable.Clave))
            .Select(x => new { x.DocumentoId, x.Variable.Clave, x.Valor }).ToListAsync(ct);
        var values = actual.GroupBy(x => x.DocumentoId).ToDictionary(x => x.Key, x => (IReadOnlyDictionary<string,string?>)x.ToDictionary(v=>v.Clave,v=>v.Valor));
        var rows = lot.Detalles.OrderBy(x => x.Fila).ThenBy(x => x.Id).Select(x => new ExportRow(x.Fila, x.Estado,
            x.Error, x.DocumentoId, x.DocumentoId.HasValue ? values.GetValueOrDefault(x.DocumentoId.Value) ?? new Dictionary<string,string?>() : JsonSerializer.Deserialize<Dictionary<string, string?>>(x.ValoresJson) ?? [],
            x.DocumentoId.HasValue ? byId.GetValueOrDefault(x.DocumentoId.Value) : null)).ToList();
        await tx.CommitAsync(ct);
        return new(id, lot.Estado, lot.CreadoEn, header.Template, header.Version, header.User, header.Type, header.Institution, rows, variables);
    }
}
