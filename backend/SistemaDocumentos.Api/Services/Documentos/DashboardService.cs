using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Models.Documentos;

namespace SistemaDocumentos.Api.Services.Documentos;

public sealed class DashboardService(ApplicationDbContext db, ConsultaDocumentalService search, IOptions<ConsultaDocumentalOptions> options,
    SistemaDocumentos.Api.Security.InstitutionAccessScope? institutionAccess = null)
{
    private static async Task<IReadOnlyList<EstadisticaGrupoDto>> TopAsync(IQueryable<EstadisticaGrupoDto> q, CancellationToken ct)
    {
        var total = await q.SumAsync(x => (int?)x.Total, ct) ?? 0;
        var top = await q.OrderByDescending(x => x.Total).ThenBy(x => x.Etiqueta).Take(10).ToListAsync(ct);
        var other = total - top.Sum(x => x.Total);
        if (other > 0) top.Add(new() { Etiqueta = "Otros", Total = other });
        return top;
    }

    public async Task<DashboardDto> GetAsync(DashboardFiltro f, bool admin, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var q = ConsultaDocumentalService.Dates(search.Base, f.Anio, f.Desde, f.Hasta).TagWith("Dashboard: agregación SQL de emisiones históricas");
        await using var snapshot = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
        var codes = options.Value.TiposConstancia.ToList();
        var summary = await q.GroupBy(x => 1).Select(g => new
        {
            Total = g.Count(), Constancias = g.Count(x => codes.Contains(x.PublicacionPlantilla.TipoDocumentoVersion.TipoDocumento.Codigo)),
            Vigentes = g.Count(x => x.Estado == EstadoDocumento.Vigente && (x.Emision.VenceEl == null || x.Emision.VenceEl > now)),
            Vencidos = g.Count(x => x.Estado == EstadoDocumento.Vencido || (x.Estado == EstadoDocumento.Vigente && x.Emision.VenceEl <= now)),
            Cancelados = g.Count(x => x.Estado == EstadoDocumento.Cancelado), Revocados = g.Count(x => x.Estado == EstadoDocumento.Revocado)
        }).SingleOrDefaultAsync(ct);
        // Identidad estable + etiqueta histórica: dos nombres/versiones del mismo tipo no se confunden.
        var types = await TopAsync(q.GroupBy(x => new { Id = x.PublicacionPlantilla.TipoDocumentoVersion.TipoDocumentoId, x.PublicacionPlantilla.TipoDocumentoVersion.Nombre })
            .Select(g => new EstadisticaGrupoDto { Clave = g.Key.Id.ToString(), Etiqueta = g.Key.Nombre, Total = g.Count() }), ct);
        var years = await q.GroupBy(x => x.Emision.EmitidoEn.Year).OrderBy(g => g.Key)
            .Select(g => new EstadisticaGrupoDto { Clave = g.Key.ToString(), Etiqueta = g.Key.ToString(), Total = g.Count() }).ToListAsync(ct);
        var courses = await TopAsync(search.DynamicGroups(q, true), ct);
        var events = await TopAsync(search.DynamicGroups(q, false), ct);
        var signers = await TopAsync(db.DocumentoFirmas.AsNoTracking().Where(d => q.Any(x => x.Id == d.DocumentoId))
            .Select(d => new { d.DocumentoId, Id = d.Firma.FirmanteId, Nombre = d.Firma.Firmante.PersonaVersion.Nombre + " " + (d.Firma.Firmante.PersonaVersion.ApellidoPaterno ?? "") + " " + (d.Firma.Firmante.PersonaVersion.ApellidoMaterno ?? "") })
            .Distinct().GroupBy(d => new { d.Id, d.Nombre }).Select(g => new EstadisticaGrupoDto { Clave = g.Key.Id.ToString(), Etiqueta = g.Key.Nombre.Trim(), Total = g.Count() }), ct);
        var v = db.Validaciones.AsNoTracking().Where(x => x.Metodo == "QR");
        // Para QR el periodo corresponde a la consulta, no al año en el folio o emisión.
        if (f.Anio.HasValue) { var a = new DateTime(f.Anio.Value, 1, 1, 0, 0, 0, DateTimeKind.Utc); var b = a.AddYears(1); v = v.Where(x => x.ConsultadoEn >= a && x.ConsultadoEn < b); }
        if (f.Desde.HasValue) { var a = f.Desde.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc); v = v.Where(x => x.ConsultadoEn >= a); }
        if (f.Hasta.HasValue) { var b = f.Hasta.Value.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc); v = v.Where(x => x.ConsultadoEn < b); }
        var attempts = await v.CountAsync(ct);
        var successes = await v.CountAsync(x => x.Resultado == ResultadoValidacion.Valido, ct);
        var unique = await v.Where(x => x.Resultado == ResultadoValidacion.Valido && x.DocumentoId != null).Select(x => x.DocumentoId).Distinct().CountAsync(ct);
        var last = await search.Project(q.OrderByDescending(x => x.Emision.EmitidoEn).ThenByDescending(x => x.Id).Take(5)).ToListAsync(ct);
        await search.CompleteAsync(last, ct, now);
        List<ActividadDashboardDto> activity;
        if (admin && (institutionAccess == null || institutionAccess.Global))
        {
            var logs = db.Bitacoras.AsNoTracking().AsQueryable();
            if (f.Anio.HasValue) logs = logs.Where(x => x.CreadoEn.Year == f.Anio);
            if (f.Desde.HasValue) { var a = f.Desde.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc); logs = logs.Where(x => x.CreadoEn >= a); }
            if (f.Hasta.HasValue) { var b = f.Hasta.Value.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc); logs = logs.Where(x => x.CreadoEn < b); }
            activity = await logs.OrderByDescending(x => x.CreadoEn).ThenByDescending(x => x.Id).Take(6)
                .Select(x => new ActividadDashboardDto(x.CreadoEn, x.Accion, x.Entidad, x.Resultado)).ToListAsync(ct);
        }
        else activity = last.Select(x => new ActividadDashboardDto(x.FechaUtc, "DocumentoEmitido", "Documento", x.Estado)).ToList();
        activity = activity.Select(x => x with { FechaUtc = DateTime.SpecifyKind(x.FechaUtc, DateTimeKind.Utc) }).ToList();
        await snapshot.CommitAsync(ct);
        return new(summary?.Total ?? 0, summary?.Constancias ?? 0, summary?.Vigentes ?? 0, summary?.Vencidos ?? 0,
            summary?.Cancelados ?? 0, summary?.Revocados ?? 0, unique, attempts, successes, types, courses, events, years, signers, activity, last, now);
    }
}
