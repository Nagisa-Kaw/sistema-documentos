using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SistemaDocumentos.Api.Models;
using SistemaDocumentos.Api.Models.Documentos;
using SistemaDocumentos.Api.Models.Plantillas;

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
    public DbSet<Institucion> Instituciones => Set<Institucion>();
    public DbSet<InstitucionVersion> InstitucionVersiones => Set<InstitucionVersion>();
    public DbSet<Documento> Documentos => Set<Documento>();
    public DbSet<DocumentoDato> DocumentoDatos => Set<DocumentoDato>();
    public DbSet<EmisionDocumento> EmisionesDocumento => Set<EmisionDocumento>();
    public DbSet<FolioSecuencia> FolioSecuencias => Set<FolioSecuencia>();
    public DbSet<Validacion> Validaciones => Set<Validacion>();
    public DbSet<Lote> Lotes => Set<Lote>();
    public DbSet<LoteDetalle> LoteDetalles => Set<LoteDetalle>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.HasCharSet("utf8mb4");
        builder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }
}
