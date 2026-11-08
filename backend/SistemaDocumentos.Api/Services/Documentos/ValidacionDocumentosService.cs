using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Models.Documentos;

namespace SistemaDocumentos.Api.Services.Documentos;

public sealed class ValidacionDocumentosService(ApplicationDbContext dbContext)
{
    public async Task<ValidacionDocumentoDto> ConsultarAsync(
        string? identificador,
        bool porToken,
        string? ip,
        string? userAgent,
        CancellationToken cancellationToken)
    {
        var valor = identificador?.Trim().ToLowerInvariant() ?? string.Empty;
        var ahora = DateTime.UtcNow;
        var largoEsperado = porToken ? 64 : 48;
        var formatoValido = valor.Length == largoEsperado && valor.All(Uri.IsHexDigit);

        var emision = formatoValido
            ? await dbContext.EmisionesDocumento.IgnoreQueryFilters().AsNoTracking()
                .Where(x => porToken ? x.TokenQr == valor : x.CodigoValidacion == valor)
                .Select(x => new
                {
                    x.DocumentoId,
                    x.Folio,
                    x.EmitidoEn,
                    x.VenceEl,
                    x.Documento.Estado,
                    TipoDocumento = x.Documento.PublicacionPlantilla.TipoDocumentoVersion.Nombre,
                    Institucion = x.Documento.InstitucionId == null ? "Pendiente de clasificación" : x.Documento.PublicacionPlantilla.PlantillaVersion.InstitucionVersion.Nombre
                })
                .SingleOrDefaultAsync(cancellationToken)
            : null;

        var resultado = ResolverResultado(emision?.Estado, emision?.VenceEl, ahora);

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{(porToken ? "qr" : "codigo")}:{valor}"));
        dbContext.Validaciones.Add(new Validacion
        {
            DocumentoId = emision?.DocumentoId,
            ConsultadoEn = ahora,
            Resultado = resultado,
            Metodo = porToken ? "QR" : "CODIGO",
            IdentificadorHash = Convert.ToHexStringLower(hash),
            Ip = Limitar(ip, 45),
            UserAgent = Limitar(userAgent, 512)
        });
        await dbContext.SaveChangesAsync(cancellationToken);

        if (emision is null)
        {
            return new ValidacionDocumentoDto(false, "NoEncontrado", null, null, null, null, null, null);
        }

        var changedAt = resultado is ResultadoValidacion.Cancelado or ResultadoValidacion.Revocado
            ? await dbContext.DocumentoEstadosHistorial.IgnoreQueryFilters().Where(x => x.DocumentoId == emision.DocumentoId).Select(x => (DateTime?)x.CambiadoEn).SingleOrDefaultAsync(cancellationToken)
            : null;
        return new ValidacionDocumentoDto(
            resultado == ResultadoValidacion.Valido,
            resultado.ToString(),
            emision.Folio,
            resultado == ResultadoValidacion.Valido ? "Vigente" : resultado.ToString(),
            emision.TipoDocumento,
            emision.Institucion,
            DateTime.SpecifyKind(emision.EmitidoEn, DateTimeKind.Utc),
            emision.VenceEl.HasValue ? DateTime.SpecifyKind(emision.VenceEl.Value, DateTimeKind.Utc) : null,
            changedAt.HasValue ? DateTime.SpecifyKind(changedAt.Value, DateTimeKind.Utc) : null);
    }

    private static string? Limitar(string? value, int length) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Length <= length ? value : value[..length];

    // Función pura para comprobar estados sin alterar emisiones reales de MySQL.
    public static ResultadoValidacion ResolverResultado(EstadoDocumento? estado, DateTime? venceEl, DateTime ahoraUtc) =>
        (estado is null ? (EstadoDocumento?)null : DocumentoEstados.Actual(estado.Value, venceEl, ahoraUtc)) switch
        {
            null => ResultadoValidacion.NoEncontrado,
            EstadoDocumento.Cancelado => ResultadoValidacion.Cancelado,
            EstadoDocumento.Revocado => ResultadoValidacion.Revocado,
            EstadoDocumento.Vencido => ResultadoValidacion.Vencido,
            _ => ResultadoValidacion.Valido
        };
}
