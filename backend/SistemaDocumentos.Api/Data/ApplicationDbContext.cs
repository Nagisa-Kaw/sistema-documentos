using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SistemaDocumentos.Api.Models;
using SistemaDocumentos.Api.Models.Documentos;
using SistemaDocumentos.Api.Models.Plantillas;
using SistemaDocumentos.Api.Models.Firmantes;

namespace SistemaDocumentos.Api.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Plantilla> Plantillas => Set<Plantilla>();
    public DbSet<PlantillaVersion> PlantillaVersiones => Set<PlantillaVersion>();
    public DbSet<Recurso> Recursos => Set<Recurso>();
    public DbSet<Variable> Variables => Set<Variable>();
    public DbSet<PlantillaVariable> PlantillaVariables => Set<PlantillaVariable>();
    public DbSet<PublicacionPlantilla> PublicacionesPlantilla => Set<PublicacionPlantilla>();
    public DbSet<TipoDocumento> TiposDocumento => Set<TipoDocumento>();
    public DbSet<TipoDocumentoVersion> TipoDocumentoVersiones => Set<TipoDocumentoVersion>();
    public DbSet<Institucion> Instituciones => Set<Institucion>();
    public DbSet<InstitucionVersion> InstitucionVersiones => Set<InstitucionVersion>();
    public DbSet<Documento> Documentos => Set<Documento>();
    public DbSet<DocumentoDato> DocumentoDatos => Set<DocumentoDato>();
    public DbSet<EmisionDocumento> EmisionesDocumento => Set<EmisionDocumento>();
    public DbSet<FolioSecuencia> FolioSecuencias => Set<FolioSecuencia>();
    public DbSet<Validacion> Validaciones => Set<Validacion>();
    public DbSet<Lote> Lotes => Set<Lote>();
    public DbSet<LoteDetalle> LoteDetalles => Set<LoteDetalle>();
    public DbSet<Persona> Personas => Set<Persona>();
    public DbSet<PersonaVersion> PersonaVersiones => Set<PersonaVersion>();
    public DbSet<Firmante> Firmantes => Set<Firmante>();
    public DbSet<Firma> Firmas => Set<Firma>();
    public DbSet<PlantillaFirmante> PlantillaFirmantes => Set<PlantillaFirmante>();
    public DbSet<DocumentoFirma> DocumentoFirmas => Set<DocumentoFirma>();
    public DbSet<Bitacora> Bitacoras => Set<Bitacora>();
    public DbSet<DocumentoEstadoHistorial> DocumentoEstadosHistorial => Set<DocumentoEstadoHistorial>();
    public DbSet<DocumentoRelacion> DocumentoRelaciones => Set<DocumentoRelacion>();
    public DbSet<ReemisionSolicitud> ReemisionSolicitudes => Set<ReemisionSolicitud>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.HasCharSet("utf8mb4");
        builder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }
}
