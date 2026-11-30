using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Models.Documentos;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Usuarios;

public sealed class AuditoriaService(ApplicationDbContext db)
{
    // UNION ALL de fuentes existentes. No materializar antes de filtrar/paginar.
    private IQueryable<AuditoriaEventoDto> Rows()
    {
        var bitacora = db.Bitacoras.AsNoTracking().Select(x => new AuditoriaEventoDto
        {
            Fuente = "Bitacora",
            Id = x.Id,
            FechaUtc = x.CreadoEn,
            UsuarioId = x.UsuarioId,
            Usuario = x.UsuarioIdentificador ?? (x.Usuario == null ? "Sistema / anónimo" : x.Usuario.Email ?? x.Usuario.UserName ?? "Cuenta histórica"),
            Accion = x.Accion,
            Entidad = x.Entidad,
            Referencia = x.EntidadId ?? "",
            Resultado = x.Resultado
        });
        var emitted = db.Documentos.AsNoTracking().Select(x => new AuditoriaEventoDto
        {
            Fuente = "Emision",
            Id = x.Id,
            FechaUtc = x.CreadoEn,
            UsuarioId = x.CreadoPorUsuarioId,
            Usuario = x.CreadoPorUsuario.Email ?? "Cuenta histórica",
            Accion = "DocumentoEmitido",
            Entidad = "Documento",
            Referencia = x.Emision.Folio,
            Resultado = "Correcto"
        });
        var publications = db.PublicacionesPlantilla.AsNoTracking().Select(x => new AuditoriaEventoDto
        {
            Fuente = "Publicacion",
            Id = x.Id,
            FechaUtc = x.PublicadaEn,
            UsuarioId = x.PublicadoPorUsuarioId,
            Usuario = x.PublicadoPorUsuario.Email ?? "Cuenta histórica",
            Accion = "PlantillaPublicada",
            Entidad = "Plantilla",
            Referencia = x.PlantillaVersion.PlantillaId.ToString() + " / v" + x.PlantillaVersion.Numero.ToString(),
            Resultado = "Correcto"
        });
        var validations = db.Validaciones.AsNoTracking().Select(x => new AuditoriaEventoDto
        {
            Fuente = "Validacion",
            Id = x.Id,
            FechaUtc = x.ConsultadoEn,
            UsuarioId = null,
            Usuario = "Consulta pública",
            Accion = x.Metodo == "QR" ? "ValidacionQR" : "ValidacionManual",
            Entidad = "Validacion",
            Referencia = x.Documento == null ? "Sin coincidencia" : x.Documento.Emision.Folio,
            Resultado = x.Resultado == ResultadoValidacion.Valido ? "Valido" : x.Resultado == ResultadoValidacion.Vencido ? "Vencido" : x.Resultado == ResultadoValidacion.Cancelado ? "Cancelado" : x.Resultado == ResultadoValidacion.Revocado ? "Revocado" : "NoEncontrado"
        });
        return bitacora.Concat(emitted).Concat(publications).Concat(validations);
    }
    public async Task<AuditoriaPaginaDto> ListAsync(AuditoriaFiltro f, CancellationToken ct)
    {
        if (f.Pagina < 1 || f.Pagina > 100000 || f.Tamano is not (25 or 50 or 100) || f.Buscar?.Length > 120 || f.Usuario?.Length > 255 || f.Accion?.Length > 80 || f.Entidad?.Length > 80 || f.Resultado?.Length > 40)
            throw PlantillasApiException.BadRequest("Filtros o paginación inválidos.");
        var corte = f.Corte.HasValue ? DateTime.SpecifyKind(f.Corte.Value, DateTimeKind.Utc) : DateTime.UtcNow;
        if (corte > DateTime.UtcNow.AddSeconds(5) || (f.Desde.HasValue && f.Hasta.HasValue && f.Desde > f.Hasta)) throw PlantillasApiException.BadRequest("Intervalo de fechas inválido.");
        var query = Rows().Where(x => x.FechaUtc <= corte);
        if (f.Desde.HasValue) query = query.Where(x => x.FechaUtc >= f.Desde);
        if (f.Hasta.HasValue) query = query.Where(x => x.FechaUtc <= f.Hasta);
        if (!string.IsNullOrEmpty(f.Usuario)) query = query.Where(x => x.UsuarioId == f.Usuario);
        if (!string.IsNullOrEmpty(f.Accion)) query = query.Where(x => x.Accion == f.Accion);
        if (!string.IsNullOrEmpty(f.Entidad)) query = query.Where(x => x.Entidad == f.Entidad);
        if (!string.IsNullOrEmpty(f.Resultado)) query = query.Where(x => x.Resultado == f.Resultado);
        if (!string.IsNullOrWhiteSpace(f.Buscar)) { var value = f.Buscar.Trim(); query = query.Where(x => x.Referencia.Contains(value) || x.Usuario.Contains(value) || x.Accion.Contains(value) || x.Entidad.Contains(value)); }
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(x => x.FechaUtc).ThenBy(x => x.Fuente).ThenByDescending(x => x.Id).Skip((f.Pagina - 1) * f.Tamano).Take(f.Tamano).ToListAsync(ct);
        return new(items, total, f.Pagina, f.Tamano, corte);
    }
    public async Task<object> OptionsAsync(CancellationToken ct) => new
    {
        usuarios = await db.Users.AsNoTracking().OrderBy(x => x.Email).Select(x => new { x.Id, Email = x.Email ?? x.UserName }).ToListAsync(ct),
        acciones = await Rows().Select(x => x.Accion).Distinct().OrderBy(x => x).ToListAsync(ct),
        entidades = await Rows().Select(x => x.Entidad).Distinct().OrderBy(x => x).ToListAsync(ct),
        resultados = new[] { "Correcto", "Rechazado", "Valido", "Vencido", "Cancelado", "Revocado", "NoEncontrado" }
    };
    public async Task<AuditoriaDetalleDto> DetailAsync(string source, long id, CancellationToken ct)
    {
        var item = await Rows().SingleOrDefaultAsync(x => x.Fuente == source && x.Id == id, ct) ?? throw PlantillasApiException.NotFound("El evento no existe.");
        var data = new Dictionary<string, string> { ["Descripción"] = item.Accion + " · " + item.Entidad + " " + item.Referencia };
        if (source == "Bitacora")
        {
            var stored = await db.Bitacoras.AsNoTracking().SingleAsync(x => x.Id == id, ct);
            data["Identificador del actor"] = stored.UsuarioIdentificador == null ? "Actual; snapshot no disponible para este evento antiguo" : "Conservado al registrar el evento";
            if (stored.Entidad == "Usuario" && stored.Accion is "UsuarioCreado" or "UsuarioRolCambiado" && stored.Detalle != null)
                data["Cambio de permisos"] = stored.Detalle;
            // Nunca devolver JSON ni texto libre heredado: únicamente valores escalares administrativos permitidos.
            if (!string.IsNullOrWhiteSpace(stored.DatosNuevos))
            {
                using var json = JsonDocument.Parse(stored.DatosNuevos);
                var root = json.RootElement; if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("Datos", out var nested) && nested.ValueKind == JsonValueKind.Object) root = nested;
                if (root.ValueKind == JsonValueKind.Object) foreach (var p in root.EnumerateObject())
                {
                    if (new[] { "Version", "Activo", "Activa", "EstadoAnterior", "EstadoNuevo", "Http", "Numero" }.Contains(p.Name) && p.Value.ValueKind is JsonValueKind.String or JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False)
                        data[p.Name] = p.Value.ToString()[..Math.Min(120, p.Value.ToString().Length)];
                    // Only the new typed evolution events expose these explicit administrative scalars.
                    // Never return design JSON, signature bytes, hashes, credentials or emission tokens.
                    if (stored.Accion is "PlantillaClonada" or "PlantillaVersionRestaurada" or "CambioMasivoFirmante" or "CambioMasivoFirmanteIniciado" or "CambioMasivoFirmanteResultados")
                    {
                        if (p.Name == "Motivo" && p.Value.ValueKind == JsonValueKind.String)
                            data["Motivo"] = p.Value.GetString()![..Math.Min(1000, p.Value.GetString()!.Length)];
                        else if (new[] { "PlantillaOrigenId", "VersionOrigen", "VersionOrigenId", "NuevaVersionId", "Cantidad", "Actualizadas", "Errores", "Marcadores" }.Contains(p.Name) && p.Value.ValueKind == JsonValueKind.Number)
                            data[p.Name] = p.Value.ToString();
                    }
                }
            }
        }
        return new(item, data);
    }
}
