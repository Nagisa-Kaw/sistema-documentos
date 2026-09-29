using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaDocumentos.Api.Models.Firmantes;

namespace SistemaDocumentos.Api.Data.Configurations;

public sealed class PersonaConfiguration : IEntityTypeConfiguration<Persona>
{
    public void Configure(EntityTypeBuilder<Persona> b) { b.ToTable("Persona"); b.HasKey(x => x.Id); }
}
public sealed class PersonaVersionConfiguration : IEntityTypeConfiguration<PersonaVersion>
{
    public void Configure(EntityTypeBuilder<PersonaVersion> b)
    {
        b.ToTable("PersonaVersion", t => t.HasCheckConstraint("CK_PersonaVersion_Numero", "`Numero` > 0"));
        b.HasKey(x => x.Id); b.HasIndex(x => new { x.PersonaId, x.Numero }).IsUnique();
        b.Property(x => x.Nombre).HasMaxLength(200);
        b.Property(x => x.ApellidoPaterno).HasMaxLength(100); b.Property(x => x.ApellidoMaterno).HasMaxLength(100);
        b.Property(x => x.Tratamiento).HasMaxLength(50);
        b.HasOne(x => x.Persona).WithMany().HasForeignKey(x => x.PersonaId).OnDelete(DeleteBehavior.Restrict);
    }
}
public sealed class FirmanteConfiguration : IEntityTypeConfiguration<Firmante>
{
    public void Configure(EntityTypeBuilder<Firmante> b)
    {
        b.ToTable("Firmante", t => t.HasCheckConstraint("CK_Firmante_Vigencia", "`Fin` IS NULL OR `Fin` >= `Inicio`"));
        b.HasKey(x => x.Id); b.Property(x => x.Cargo).HasMaxLength(150);
        b.HasOne(x => x.PersonaVersion).WithMany().HasForeignKey(x => x.PersonaVersionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.InstitucionVersion).WithMany().HasForeignKey(x => x.InstitucionVersionId).OnDelete(DeleteBehavior.Restrict);
    }
}
public sealed class FirmaConfiguration : IEntityTypeConfiguration<Firma>
{
    public void Configure(EntityTypeBuilder<Firma> b)
    {
        b.ToTable("Firma", t => t.HasCheckConstraint("CK_Firma_Numero", "`Numero` > 0"));
        b.HasKey(x => x.Id); b.HasIndex(x => new { x.FirmanteId, x.Numero }).IsUnique();
        b.HasOne(x => x.Firmante).WithMany(x => x.Firmas).HasForeignKey(x => x.FirmanteId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Recurso).WithMany().HasForeignKey(x => x.RecursoId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.SelloRecurso).WithMany().HasForeignKey(x => x.SelloRecursoId).OnDelete(DeleteBehavior.Restrict);
    }
}
public sealed class PlantillaFirmanteConfiguration : IEntityTypeConfiguration<PlantillaFirmante>
{
    public void Configure(EntityTypeBuilder<PlantillaFirmante> b)
    {
        b.ToTable("PlantillaFirmante"); b.HasKey(x => new { x.PlantillaVersionId, x.Marcador });
        b.Property(x => x.Marcador).HasMaxLength(80);
        b.HasIndex(x => new { x.PlantillaVersionId, x.Orden }).IsUnique();
        b.HasOne(x => x.PlantillaVersion).WithMany().HasForeignKey(x => x.PlantillaVersionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Firma).WithMany().HasForeignKey(x => x.FirmaId).OnDelete(DeleteBehavior.Restrict);
    }
}
public sealed class DocumentoFirmaConfiguration : IEntityTypeConfiguration<DocumentoFirma>
{
    public void Configure(EntityTypeBuilder<DocumentoFirma> b)
    {
        b.ToTable("DocumentoFirma", t => t.HasCheckConstraint("CK_DocumentoFirma_Orden", "`Orden` > 0"));
        b.HasKey(x => new { x.DocumentoId, x.Marcador }); b.Property(x => x.Marcador).HasMaxLength(80);
        b.HasIndex(x => new { x.DocumentoId, x.Orden }).IsUnique();
        b.HasOne(x => x.Documento).WithMany().HasForeignKey(x => x.DocumentoId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Firma).WithMany().HasForeignKey(x => x.FirmaId).OnDelete(DeleteBehavior.Restrict);
    }
}
public sealed class BitacoraConfiguration : IEntityTypeConfiguration<Bitacora>
{
    public void Configure(EntityTypeBuilder<Bitacora> b)
    {
        b.ToTable("Bitacora"); b.HasKey(x => x.Id);
        b.Property(x => x.Resultado).HasMaxLength(40).HasDefaultValue("Correcto");
        b.Property(x => x.UsuarioIdentificador).HasMaxLength(256);
        b.HasIndex(x => new { x.CreadoEn, x.Id });
        b.HasIndex(x => new { x.UsuarioId, x.CreadoEn, x.Id });
        b.Property(x => x.Accion).HasMaxLength(80); b.Property(x => x.Entidad).HasMaxLength(80);
        b.Property(x => x.EntidadId).HasMaxLength(100); b.Property(x => x.Detalle).HasMaxLength(2000);
        b.Property(x => x.IP).HasMaxLength(45);
        b.Property(x => x.DatosAnteriores).HasColumnType("json"); b.Property(x => x.DatosNuevos).HasColumnType("json");
        b.HasIndex(x => new { x.Entidad, x.EntidadId, x.CreadoEn });
        b.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
    }
}
