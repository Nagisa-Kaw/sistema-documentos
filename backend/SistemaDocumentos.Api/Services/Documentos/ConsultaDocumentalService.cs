using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Models.Documentos;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Documentos;

public sealed class ConsultaDocumentalService(ApplicationDbContext db, IOptions<ConsultaDocumentalOptions> options)
{
    private readonly List<string> nombres = ConsultaDocumentalOptions.Keys(options.Value.Nombre);
    private readonly List<string> cursos = ConsultaDocumentalOptions.Keys(options.Value.Curso);
    private readonly List<string> eventos = ConsultaDocumentalOptions.Keys(options.Value.Evento);
    internal IQueryable<Documento> Base => db.Documentos.AsNoTracking().Where(x => x.Emision != null);

    public async Task<string> ValidationUrlAsync(long id, string publicBaseUrl, CancellationToken ct)
    {
        var token = await db.EmisionesDocumento.AsNoTracking().Where(x => x.DocumentoId == id).Select(x => x.TokenQr).SingleOrDefaultAsync(ct)
            ?? throw PlantillasApiException.NotFound("El documento no existe.");
        return publicBaseUrl.TrimEnd('/') + "/Validacion/Documento/" + Uri.EscapeDataString(token);
    }

    internal static IQueryable<Documento> Dates(IQueryable<Documento> q, int? year, DateOnly? from, DateOnly? to)
    {
        if (year is < 1 or > 9998 || from?.Year == 9999 || to?.Year == 9999 || (from.HasValue && to.HasValue && from > to))
            throw PlantillasApiException.BadRequest("El año o intervalo de fechas UTC no es válido.");
        if (year.HasValue) { var a = new DateTime(year.Value, 1, 1, 0, 0, 0, DateTimeKind.Utc); var b = a.AddYears(1); q = q.Where(x => x.Emision.EmitidoEn >= a && x.Emision.EmitidoEn < b); }
        if (from.HasValue) { var a = from.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc); q = q.Where(x => x.Emision.EmitidoEn >= a); }
        if (to.HasValue) { var b = to.Value.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc); q = q.Where(x => x.Emision.EmitidoEn < b); }
        return q;
    }

    private static IEnumerable<string> Words(string? value) => (value ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct();
    private static IQueryable<Documento> Dynamic(IQueryable<Documento> q, List<string> keys, string? input, bool exact = false)
    {
        // Todos los términos deben estar en EL MISMO valor. Collation ai_ci del modelo real.
        // Intersectar los IDs de DocumentoDato antes de filtrar evita materializar valores.
        if (string.IsNullOrWhiteSpace(input)) return q;
        if (exact) { var value = input.Trim(); return q.Where(x => x.Datos.Any(d => keys.Contains(d.Variable.Clave.Replace("_", "").Replace("-", "").Replace(" ", "").ToUpper()) && d.Valor != null && d.Valor.Trim() == value)); }
        return q.Where(BuildDynamicPredicate(keys, Words(input).ToArray()));
    }

    private static System.Linq.Expressions.Expression<Func<Documento, bool>> BuildDynamicPredicate(List<string> keys, string[] words)
    {
        // Combinar expresiones sobre el mismo DocumentoDato; EF parametriza los términos.
        System.Linq.Expressions.Expression<Func<DocumentoDato, bool>> p = d => keys.Contains(d.Variable.Clave.Replace("_", "").Replace("-", "").Replace(" ", "").ToUpper()) && d.Valor != null;
        foreach (var word in words)
        {
            System.Linq.Expressions.Expression<Func<DocumentoDato, bool>> term = d => d.Valor!.Contains(word);
            var body = new ReplaceParameter(term.Parameters[0], p.Parameters[0]).Visit(term.Body)!;
            p = System.Linq.Expressions.Expression.Lambda<Func<DocumentoDato, bool>>(System.Linq.Expressions.Expression.AndAlso(p.Body, body), p.Parameters);
        }
        var document = System.Linq.Expressions.Expression.Parameter(typeof(Documento), "x");
        var any = System.Linq.Expressions.Expression.Call(typeof(Enumerable), nameof(Enumerable.Any), [typeof(DocumentoDato)], System.Linq.Expressions.Expression.Property(document, nameof(Documento.Datos)), p);
        return System.Linq.Expressions.Expression.Lambda<Func<Documento, bool>>(any, document);
    }
    private sealed class ReplaceParameter(System.Linq.Expressions.ParameterExpression from, System.Linq.Expressions.ParameterExpression to) : System.Linq.Expressions.ExpressionVisitor
    { protected override System.Linq.Expressions.Expression VisitParameter(System.Linq.Expressions.ParameterExpression node) => node == from ? to : base.VisitParameter(node); }

    internal IQueryable<Documento> Filter(DocumentoBusquedaFiltro f)
    {
        if (f.Pagina < 1 || f.Pagina > 100000 || f.Tamano is not (25 or 50 or 100) || f.Orden is not ("fecha" or "folio") ||
            new[] { f.Nombre, f.Folio, f.Curso, f.Evento, f.Firmante, f.Tipo, f.Institucion }.Any(x => x?.Length > 120) ||
            f.TipoId <= 0 || f.FirmanteId <= 0 || f.InstitucionId <= 0 || (f.Fecha.HasValue && (f.Desde.HasValue || f.Hasta.HasValue)))
            throw PlantillasApiException.BadRequest("Filtros, orden o paginación inválidos.");
        var q = Dates(Base, f.Anio, f.Fecha ?? f.Desde, f.Fecha ?? f.Hasta);
        q = Dynamic(q, nombres, f.Nombre); q = Dynamic(q, cursos, f.Curso, f.CursoExacto); q = Dynamic(q, eventos, f.Evento, f.EventoExacto);
        if (!string.IsNullOrWhiteSpace(f.Folio)) { var v = f.Folio.Trim(); q = f.FolioExacto ? q.Where(x => x.Emision.Folio == v) : q.Where(x => x.Emision.Folio.Contains(v)); }
        foreach (var v in Words(f.Tipo)) q = q.Where(x => x.PublicacionPlantilla.TipoDocumentoVersion.Nombre.Contains(v));
        foreach (var v in Words(f.Institucion)) q = q.Where(x => x.PublicacionPlantilla.PlantillaVersion.InstitucionVersion.Nombre.Contains(v));
        if (f.TipoId.HasValue) q = q.Where(x => x.PublicacionPlantilla.TipoDocumentoVersion.TipoDocumentoId == f.TipoId);
        if (f.InstitucionId.HasValue) q = q.Where(x => x.PublicacionPlantilla.PlantillaVersion.InstitucionVersion.InstitucionId == f.InstitucionId);
        if (f.Lote.HasValue) q = q.Where(x => db.LoteDetalles.Any(d => d.DocumentoId == x.Id && d.LoteId == f.Lote));
        if (f.FirmanteId.HasValue) q = q.Where(x => db.DocumentoFirmas.Any(d => d.DocumentoId == x.Id && d.Firma.FirmanteId == f.FirmanteId));
        if (!string.IsNullOrWhiteSpace(f.Firmante))
        {
            var signers = db.DocumentoFirmas.AsNoTracking();
            foreach (var v in Words(f.Firmante)) signers = signers.Where(d => (d.Firma.Firmante.PersonaVersion.Nombre + " " + (d.Firma.Firmante.PersonaVersion.ApellidoPaterno ?? "") + " " + (d.Firma.Firmante.PersonaVersion.ApellidoMaterno ?? "")).Contains(v));
            q = q.Where(x => signers.Any(d => d.DocumentoId == x.Id));
        }
        var now = DateTime.UtcNow;
        if (!string.IsNullOrEmpty(f.Estado)) q = f.Estado switch
        {
            "Vigente" => q.Where(x => x.Estado == EstadoDocumento.Vigente && (x.Emision.VenceEl == null || x.Emision.VenceEl > now)),
            "Vencido" => q.Where(x => x.Estado == EstadoDocumento.Vencido || (x.Estado == EstadoDocumento.Vigente && x.Emision.VenceEl <= now)),
            "Cancelado" => q.Where(x => x.Estado == EstadoDocumento.Cancelado),
            "Revocado" => q.Where(x => x.Estado == EstadoDocumento.Revocado),
            _ => throw PlantillasApiException.BadRequest("Estado inválido.")
        };
        return q;
    }
    public async Task<DocumentoBusquedaPaginaDto> SearchAsync(DocumentoBusquedaFiltro f, CancellationToken ct)
    {
        var q = Filter(f).TagWith("Buscador: filtros SQL, sin recursos ni diseño");
        await using var snapshot = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
        var count = await q.CountAsync(ct);
        var ordered = f.Orden == "folio" ? (f.Ascendente ? q.OrderBy(x => x.Emision.Folio) : q.OrderByDescending(x => x.Emision.Folio)) :
            f.Ascendente ? q.OrderBy(x => x.Emision.EmitidoEn) : q.OrderByDescending(x => x.Emision.EmitidoEn);
        var rows = await Project(ordered.ThenByDescending(x => x.Id).Skip((f.Pagina - 1) * f.Tamano).Take(f.Tamano)).ToListAsync(ct);
        await CompleteAsync(rows, ct);
        await snapshot.CommitAsync(ct);
        return new(rows, count, f.Pagina, f.Tamano);
    }
    internal IQueryable<DocumentoBusquedaDto> Project(IQueryable<Documento> q) => q.Select(x => new DocumentoBusquedaDto
    {
        Id = x.Id, Folio = x.Emision.Folio, FechaUtc = x.Emision.EmitidoEn,
        Tipo = x.PublicacionPlantilla.TipoDocumentoVersion.Nombre,
        Institucion = x.PublicacionPlantilla.PlantillaVersion.InstitucionVersion.Nombre,
        Nombre = x.Datos.Where(d => nombres.Contains(d.Variable.Clave.Replace("_", "").Replace("-", "").Replace(" ", "").ToUpper()) && d.Valor != null && d.Valor.Trim() != "").OrderBy(d => d.VariableId).Select(d => d.Valor!.Trim()).FirstOrDefault(),
        EstadoGuardado = x.Estado, VenceEl = x.Emision.VenceEl,
        Lote = db.LoteDetalles.Where(d => d.DocumentoId == x.Id).Select(d => (Guid?)d.LoteId).FirstOrDefault()
    });
    internal async Task CompleteAsync(List<DocumentoBusquedaDto> rows, CancellationToken ct, DateTime? asOfUtc = null)
    {
        var ids = rows.Select(x => x.Id).ToList();
        if (ids.Count == 0) return;
        var firms = await db.DocumentoFirmas.AsNoTracking().Where(d => ids.Contains(d.DocumentoId)).OrderBy(d => d.Orden)
            .Select(d => new { d.DocumentoId, d.Firma.FirmanteId, Nombre = d.Firma.Firmante.PersonaVersion.Nombre + " " + (d.Firma.Firmante.PersonaVersion.ApellidoPaterno ?? "") + " " + (d.Firma.Firmante.PersonaVersion.ApellidoMaterno ?? ""), d.Firma.Firmante.Cargo }).ToListAsync(ct);
        var lookup = firms.ToLookup(x => x.DocumentoId);
        var now = asOfUtc ?? DateTime.UtcNow;
        foreach (var row in rows) { row.FechaUtc = DateTime.SpecifyKind(row.FechaUtc, DateTimeKind.Utc); row.Estado = DocumentoEstados.Actual(row.EstadoGuardado, row.VenceEl, now).ToString(); row.Firmantes = lookup[row.Id].Select(x => new FirmanteBusquedaDto(x.FirmanteId, x.Nombre.Trim(), x.Cargo)).Distinct().ToList(); }
    }
    internal IQueryable<EstadisticaGrupoDto> DynamicGroups(IQueryable<Documento> q, bool course)
    {
        var keys = course ? cursos : eventos;
        // Un documento con dos alias equivalentes contribuye una vez por valor.
        return db.DocumentoDatos.AsNoTracking().Where(d => q.Any(x => x.Id == d.DocumentoId) && keys.Contains(d.Variable.Clave.Replace("_", "").Replace("-", "").Replace(" ", "").ToUpper()) && d.Valor != null && d.Valor.Trim() != "")
            .Select(d => new { d.DocumentoId, Valor = d.Valor!.Trim() }).Distinct().GroupBy(d => d.Valor).Select(g => new EstadisticaGrupoDto { Clave = g.Key, Etiqueta = g.Key, Total = g.Count() });
    }
}
