using SistemaDocumentos.Api.Models.Plantillas;
using SistemaDocumentos.Api.Models.Documentos;

namespace SistemaDocumentos.Api.Models.Firmantes;

public sealed class Persona
{
    public long Id { get; set; }
    public DateTime CreadoEn { get; set; }
}

public sealed class PersonaVersion
{
    public long Id { get; set; }
    public long PersonaId { get; set; }
    public int Numero { get; set; }
    public required string Nombre { get; set; }
    public string? ApellidoPaterno { get; set; }
    public string? ApellidoMaterno { get; set; }
    public string? Tratamiento { get; set; }
    public DateTime CreadoEn { get; set; }
    public Persona Persona { get; set; } = null!;
}

// Una fila representa un nombramiento histórico inmutable en nombre/cargo/institución.
// Los cambios de datos crean otro Firmante y PersonaVersion; solo estado/fin son operativos.
public sealed class Firmante
{
    public long Id { get; set; }
    public long PersonaVersionId { get; set; }
    public long InstitucionVersionId { get; set; }
    public required string Cargo { get; set; }
    public DateOnly Inicio { get; set; }
    public DateOnly? Fin { get; set; }
    public bool Activo { get; set; } = true;
    public DateTime CreadoEn { get; set; }
    public PersonaVersion PersonaVersion { get; set; } = null!;
    public InstitucionVersion InstitucionVersion { get; set; } = null!;
    public ICollection<Firma> Firmas { get; set; } = [];
}

// Versiones de imagen inmutables, siguiendo Firma del modelo 3FN (no BLOB).
public sealed class Firma
{
    public long Id { get; set; }
    public long FirmanteId { get; set; }
    public int Numero { get; set; }
    public long RecursoId { get; set; }
    public long? SelloRecursoId { get; set; }
    public DateTime CreadoEn { get; set; }
    public Firmante Firmante { get; set; } = null!;
    public Recurso Recurso { get; set; } = null!;
    public Recurso? SelloRecurso { get; set; }
}

public sealed class PlantillaFirmante
{
    public long PlantillaVersionId { get; set; }
    public required string Marcador { get; set; }
    public long FirmaId { get; set; }
    public int Orden { get; set; }
    public PlantillaVersion PlantillaVersion { get; set; } = null!;
    public Firma Firma { get; set; } = null!;
}

// Snapshot normalizado: Firma -> Firmante -> PersonaVersion/InstitucionVersion son inmutables.
public sealed class DocumentoFirma
{
    public long DocumentoId { get; set; }
    public required string Marcador { get; set; }
    public long FirmaId { get; set; }
    public int Orden { get; set; }
    public DateTime AplicadoEn { get; set; }
    public Documento Documento { get; set; } = null!;
    public Firma Firma { get; set; } = null!;
}

// Bitácora administrativa del modelo aprobado; Validacion conserva su función de consulta pública.
public sealed class Bitacora
{
    public string Resultado { get; set; } = "Correcto";
    public string? UsuarioIdentificador { get; set; }
    public long Id { get; set; }
    public string? UsuarioId { get; set; }
    public required string Accion { get; set; }
    public required string Entidad { get; set; }
    public string? EntidadId { get; set; }
    public string? Detalle { get; set; }
    public DateTime CreadoEn { get; set; }
    public string? IP { get; set; }
    public string? DatosAnteriores { get; set; }
    public string? DatosNuevos { get; set; }
    public ApplicationUser? Usuario { get; set; }
}
