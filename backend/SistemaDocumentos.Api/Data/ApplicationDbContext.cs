using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SistemaDocumentos.Api.Models;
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

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.HasCharSet("utf8mb4");
        builder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }
}
