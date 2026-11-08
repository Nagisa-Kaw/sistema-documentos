using Microsoft.EntityFrameworkCore;
using SistemaDocumentos.Api.Models;
using SistemaDocumentos.Api.Models.Documentos;
using SistemaDocumentos.Api.Models.Plantillas;
using SistemaDocumentos.Api.Models.Firmantes;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Data;

public partial class ApplicationDbContext
{
    // Null scope is used only by explicit offline/design/maintenance constructors.
    // HTTP and workers receive a registered scope with denied access by default.
    private bool InstitutionUnrestricted => institutionAccess == null || institutionAccess.Global || institutionAccess.SystemTask;
    private long? InstitutionId => institutionAccess == null ? null : institutionAccess.InstitutionId;
    private string? InstitutionUser => institutionAccess == null ? null : institutionAccess.UserId;
    private void ConfigureInstitutions(ModelBuilder b)
    {
        b.Entity<ApplicationUser>().HasOne<Institucion>().WithMany().HasForeignKey(x => x.InstitucionId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Documento>().HasOne<Institucion>().WithMany().HasForeignKey(x => x.InstitucionId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<DocumentoOperacion>().HasOne<Institucion>().WithMany().HasForeignKey(x => x.InstitucionId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Institucion>().HasQueryFilter(x => InstitutionUnrestricted || (InstitutionId != null && x.Id == InstitutionId));
        b.Entity<InstitucionVersion>().HasQueryFilter(x => InstitutionUnrestricted || (InstitutionId != null && x.InstitucionId == InstitutionId));
        b.Entity<TipoDocumento>().HasQueryFilter(x => InstitutionUnrestricted || (InstitutionId != null && (x.InstitucionId == null || x.InstitucionId == InstitutionId)));
        b.Entity<TipoDocumentoVersion>().HasQueryFilter(x => InstitutionUnrestricted || (InstitutionId != null && (x.TipoDocumento.InstitucionId == null || x.TipoDocumento.InstitucionId == InstitutionId)));
        b.Entity<Plantilla>().HasQueryFilter(x => InstitutionUnrestricted || (InstitutionId != null &&
            (x.Versiones.Any(v => v.InstitucionVersion.InstitucionId == InstitutionId) || (x.CreadoPorUsuarioId == InstitutionUser && !x.Versiones.Any()))));
        b.Entity<PlantillaVersion>().HasQueryFilter(x => InstitutionUnrestricted || (InstitutionId != null && x.InstitucionVersion.InstitucionId == InstitutionId));
        b.Entity<PlantillaVariable>().HasQueryFilter(x => InstitutionUnrestricted || (InstitutionId != null && x.PlantillaVersion.InstitucionVersion.InstitucionId == InstitutionId));
        b.Entity<PublicacionPlantilla>().HasQueryFilter(x => InstitutionUnrestricted || (InstitutionId != null && x.PlantillaVersion.InstitucionVersion.InstitucionId == InstitutionId));
        b.Entity<Documento>().HasQueryFilter(x => InstitutionUnrestricted || (InstitutionId != null && x.InstitucionId != null && x.InstitucionId == InstitutionId));
        b.Entity<DocumentoDato>().HasQueryFilter(x => InstitutionUnrestricted || (InstitutionId != null && x.Documento.InstitucionId != null && x.Documento.InstitucionId == InstitutionId));
        b.Entity<EmisionDocumento>().HasQueryFilter(x => InstitutionUnrestricted || (InstitutionId != null && x.Documento.InstitucionId != null && x.Documento.InstitucionId == InstitutionId));
        b.Entity<DocumentoOperacion>().HasQueryFilter(x => InstitutionUnrestricted || (InstitutionId != null && x.InstitucionId != null && x.InstitucionId == InstitutionId));
        // Audit payloads may contain earlier institutional context. Local users
        // never inherit global audit or unresolved public-validation attempts.
        b.Entity<Bitacora>().HasQueryFilter(x => InstitutionUnrestricted);
        b.Entity<Validacion>().HasQueryFilter(x => InstitutionUnrestricted || (InstitutionId != null && x.DocumentoId != null && x.Documento != null && x.Documento.InstitucionId != null && x.Documento.InstitucionId == InstitutionId));
        b.Entity<DocumentoEstadoHistorial>().HasQueryFilter(x => InstitutionUnrestricted || (InstitutionId != null && x.Documento.InstitucionId != null && x.Documento.InstitucionId == InstitutionId));
        b.Entity<DocumentoRelacion>().HasQueryFilter(x => InstitutionUnrestricted || (InstitutionId != null && x.Origen.InstitucionId == InstitutionId && x.Origen.InstitucionId != null && x.Destino.InstitucionId == InstitutionId && x.Destino.InstitucionId != null));
        b.Entity<ReemisionSolicitud>().HasQueryFilter(x => InstitutionUnrestricted || (InstitutionId != null && x.Origen.InstitucionId != null && x.Origen.InstitucionId == InstitutionId));
        b.Entity<Lote>().HasQueryFilter(x => InstitutionUnrestricted || (InstitutionId != null && x.PublicacionPlantilla.PlantillaVersion.InstitucionVersion.InstitucionId == InstitutionId &&
            !LoteDetalles.IgnoreQueryFilters().Any(d => d.LoteId == x.Id && d.DocumentoId != null &&
                !Documentos.IgnoreQueryFilters().Any(doc => doc.Id == d.DocumentoId && doc.InstitucionId != null && doc.InstitucionId == InstitutionId))));
        b.Entity<LoteDetalle>().HasQueryFilter(x => InstitutionUnrestricted || (InstitutionId != null && x.Lote.PublicacionPlantilla.PlantillaVersion.InstitucionVersion.InstitucionId == InstitutionId));
        b.Entity<Firmante>().HasQueryFilter(x => InstitutionUnrestricted || (InstitutionId != null && x.InstitucionVersion.InstitucionId == InstitutionId));
        b.Entity<Firma>().HasQueryFilter(x => InstitutionUnrestricted || (InstitutionId != null && x.Firmante.InstitucionVersion.InstitucionId == InstitutionId));
        b.Entity<PlantillaFirmante>().HasQueryFilter(x => InstitutionUnrestricted || (InstitutionId != null && x.PlantillaVersion.InstitucionVersion.InstitucionId == InstitutionId));
        b.Entity<DocumentoFirma>().HasQueryFilter(x => InstitutionUnrestricted || (InstitutionId != null && x.Documento.InstitucionId != null && x.Documento.InstitucionId == InstitutionId));
        b.Entity<Persona>().HasQueryFilter(x => InstitutionUnrestricted || (InstitutionId != null && PersonaVersiones.IgnoreQueryFilters().Any(v => v.PersonaId == x.Id && Firmantes.Any(f => f.PersonaVersionId == v.Id && f.InstitucionVersion.InstitucionId == InstitutionId))));
        b.Entity<PersonaVersion>().HasQueryFilter(x => InstitutionUnrestricted || (InstitutionId != null && Firmantes.Any(f => f.PersonaVersionId == x.Id && f.InstitucionVersion.InstitucionId == InstitutionId)));
        b.Entity<Recurso>().HasQueryFilter(x => InstitutionUnrestricted || (InstitutionId != null &&
            (EmisionesDocumento.Any(e => e.PdfRecursoId == x.Id && e.Documento.InstitucionId != null && e.Documento.InstitucionId == InstitutionId) ||
             PlantillaVersiones.Any(v => v.DisenoRecursoId == x.Id && v.InstitucionVersion.InstitucionId == InstitutionId) ||
             Firmas.Any(f => (f.RecursoId == x.Id || f.SelloRecursoId == x.Id) && f.Firmante.InstitucionVersion.InstitucionId == InstitutionId) ||
             InstitucionVersiones.Any(v => v.LogoRecursoId == x.Id && v.InstitucionId == InstitutionId))));
    }
    private async Task ValidateInstitutionWritesAsync(CancellationToken ct)
    {
        if (institutionAccess == null || institutionAccess.SystemTask) return;
        if (!institutionAccess.Allowed && ChangeTracker.Entries().Any(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted && x.Entity is not Bitacora && x.Entity is not Validacion && x.Entity is not ApplicationUser))
            throw new PlantillasApiException(403,"Institución requerida","La cuenta no dispone de acceso institucional.");
        foreach (var entry in ChangeTracker.Entries<Documento>().Where(x => x.State == EntityState.Added))
        {
            var institution = await PublicacionesPlantilla.Where(x => x.Id == entry.Entity.PublicacionPlantillaId).Select(x => (long?)x.PlantillaVersion.InstitucionVersion.InstitucionId).SingleOrDefaultAsync(ct);
            if (institution == null) throw PlantillasApiException.NotFound("La publicación no está disponible para esta institución.");
            entry.Entity.InstitucionId = institution;
        }
        if (!InstitutionUnrestricted)
        {
            foreach (var entry in ChangeTracker.Entries<ApplicationUser>().Where(x=>x.State==EntityState.Modified))
            {
                // Identity Update marks every field modified even during login.
                // Compare persisted grants, rather than rejecting unchanged fields
                // or trusting values on a newly attached entity.
                var stored = await entry.GetDatabaseValuesAsync(ct);
                if (stored == null || stored.GetValue<long?>(nameof(ApplicationUser.InstitucionId)) != entry.Entity.InstitucionId ||
                    stored.GetValue<bool>(nameof(ApplicationUser.AccesoGlobalInstitucional)) != entry.Entity.AccesoGlobalInstitucional)
                    throw new PlantillasApiException(403,"Administración global requerida","No se permite cambiar el acceso institucional de cuentas.");
            }
            if (ChangeTracker.Entries<ApplicationUser>().Any(x=>x.State==EntityState.Added))
                throw new PlantillasApiException(403,"Administración global requerida","No se permite crear cuentas fuera de la administración global.");
            foreach (var entry in ChangeTracker.Entries<Documento>().Where(x=>x.State==EntityState.Modified))
                if (entry.Property(x=>x.InstitucionId).IsModified || entry.Entity.InstitucionId != InstitutionId)
                    throw new PlantillasApiException(403,"Acceso denegado","La clasificación requiere administración global explícita.");
        }
    }
}
