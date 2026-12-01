using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SistemaDocumentos.Api.Models;
using SistemaDocumentos.Api.Models.Documentos;
using SistemaDocumentos.Api.Models.Plantillas;
using SistemaDocumentos.Api.Models.Firmantes;

namespace SistemaDocumentos.Api.Data;

public partial class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    private readonly SistemaDocumentos.Api.Security.InstitutionAccessScope? institutionAccess;

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options,
        SistemaDocumentos.Api.Security.InstitutionAccessScope? institutionAccess = null)
        : this((DbContextOptions)options, institutionAccess) { }

    protected ApplicationDbContext(DbContextOptions options, SistemaDocumentos.Api.Security.InstitutionAccessScope? institutionAccess)
        : base(options) => this.institutionAccess = institutionAccess;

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
    public DbSet<DocumentoOperacion> DocumentoOperaciones => Set<DocumentoOperacion>();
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

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => SaveChangesAsync(true, cancellationToken);

    public override int SaveChanges() => SaveChanges(true);
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        if (institutionAccess != null && !institutionAccess.SystemTask)
            throw new InvalidOperationException("Las escrituras institucionales requieren SaveChangesAsync para validar sus relaciones.");
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        await ValidateInstitutionWritesAsync(cancellationToken);
        var events = ChangeTracker.Entries<Bitacora>().Where(x => x.State == EntityState.Added).Select(x => x.Entity).ToArray();
        // List.Contains evita que C# 14 elija MemoryExtensions.Contains(Span), no traducible por EF 9.
        var ids = events.Where(x => x.UsuarioId != null && x.UsuarioIdentificador == null).Select(x => x.UsuarioId!).Distinct().ToList();
        var names = ids.Count == 0 ? new Dictionary<string, string?>() : await Users.AsNoTracking()
            .Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Email ?? x.UserName, cancellationToken);
        foreach (var item in events)
        {
            if (item.UsuarioId != null && item.UsuarioIdentificador == null) item.UsuarioIdentificador = names.GetValueOrDefault(item.UsuarioId);
            if (item.Accion == "CicloVidaIntentoFallido") item.Resultado = "Rechazado";
        }
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        if (Database.IsMySql()) builder.HasCharSet("utf8mb4");
        builder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
        ConfigureInstitutions(builder);
    }
}
