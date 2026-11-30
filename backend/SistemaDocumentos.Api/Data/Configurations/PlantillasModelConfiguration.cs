using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SistemaDocumentos.Api.Models;
using SistemaDocumentos.Api.Models.Plantillas;

namespace SistemaDocumentos.Api.Data.Configurations;

public static class PlantillasSeed
{
    public const string IntegrationUserId = "plantillas-integration-system";
    public static readonly DateTime SeedDate = new(2026, 9, 8, 0, 0, 0, DateTimeKind.Utc);
}

public sealed class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.Property(x => x.Activo).HasDefaultValue(true);
        builder.HasData(new ApplicationUser
        {
            Id = PlantillasSeed.IntegrationUserId,
            Activo = false,
            UserName = "integracion.plantillas",
            NormalizedUserName = "INTEGRACION.PLANTILLAS",
            EmailConfirmed = false,
            PhoneNumberConfirmed = false,
            TwoFactorEnabled = false,
            LockoutEnabled = true,
            AccessFailedCount = 0,
            SecurityStamp = "plantillas-integration-security-stamp",
            ConcurrencyStamp = "plantillas-integration-concurrency-stamp"
        });
    }
}

public sealed class PlantillaConfiguration : IEntityTypeConfiguration<Plantilla>
{
    public void Configure(EntityTypeBuilder<Plantilla> builder)
    {
        builder.ToTable("Plantilla");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.Nombre).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Descripcion).HasMaxLength(500);
        builder.Property(x => x.CreadoPorUsuarioId).HasMaxLength(255).IsRequired();
        builder.Property(x => x.CreadoEn).HasColumnType("datetime(6)");
        builder.HasIndex(x => x.CreadoPorUsuarioId);
        builder.HasIndex(x => x.CreadoEn);
        builder.HasOne(x => x.CreadoPorUsuario).WithMany().HasForeignKey(x => x.CreadoPorUsuarioId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class RecursoConfiguration : IEntityTypeConfiguration<Recurso>
{
    public void Configure(EntityTypeBuilder<Recurso> builder)
    {
        builder.ToTable("Recurso", table =>
        {
            table.HasCheckConstraint("CK_Recurso_Bytes", "`Bytes` >= 0");
            table.HasCheckConstraint("CK_Recurso_NombreOriginal", "CHAR_LENGTH(TRIM(`NombreOriginal`)) > 0");
            table.HasCheckConstraint("CK_Recurso_Uri", "CHAR_LENGTH(TRIM(`Uri`)) > 0 AND LOCATE('?', `Uri`) = 0 AND LOCATE('#', `Uri`) = 0");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.NombreOriginal).HasMaxLength(255).IsRequired();
        builder.Property(x => x.Uri).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Mime).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Sha256).HasColumnType("char(64)").IsRequired();
        builder.Property(x => x.CreadoEn).HasColumnType("datetime(6)");
        builder.HasIndex(x => x.Uri).IsUnique();
    }
}

public sealed class TipoDocumentoConfiguration : IEntityTypeConfiguration<TipoDocumento>
{
    public void Configure(EntityTypeBuilder<TipoDocumento> builder)
    {
        builder.ToTable("TipoDocumento");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.Codigo).HasMaxLength(40).IsRequired();
        builder.HasIndex(x => x.Codigo).IsUnique();
        builder.Property(x => x.Activo).HasDefaultValue(true);
        builder.HasOne(x => x.Institucion).WithMany().HasForeignKey(x => x.InstitucionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasData(new TipoDocumento { Id = 1, Codigo = "CONSTANCIA", Activo = true });
    }
}

public sealed class InstitucionConfiguration : IEntityTypeConfiguration<Institucion>
{
    public void Configure(EntityTypeBuilder<Institucion> builder)
    {
        builder.ToTable("Institucion");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.CreadoEn).HasColumnType("datetime(6)");
        builder.Property(x => x.Activa).HasDefaultValue(true);
        builder.HasData(new Institucion { Id = 1, CreadoEn = PlantillasSeed.SeedDate });
    }
}

public sealed class InstitucionVersionConfiguration : IEntityTypeConfiguration<InstitucionVersion>
{
    public void Configure(EntityTypeBuilder<InstitucionVersion> builder)
    {
        builder.ToTable("InstitucionVersion", table => table.HasCheckConstraint("CK_InstitucionVersion_Numero", "`Numero` > 0"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.Nombre).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Siglas).HasMaxLength(50);
        builder.Property(x => x.Direccion).HasMaxLength(500);
        builder.Property(x => x.Correo).HasMaxLength(254);
        builder.Property(x => x.Telefono).HasMaxLength(25);
        builder.Property(x => x.CreadoEn).HasColumnType("datetime(6)");
        builder.HasIndex(x => new { x.InstitucionId, x.Numero }).IsUnique();
        builder.HasIndex(x => x.LogoRecursoId);
        builder.HasOne(x => x.Institucion).WithMany(x => x.Versiones).HasForeignKey(x => x.InstitucionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.LogoRecurso).WithMany().HasForeignKey(x => x.LogoRecursoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasData(new InstitucionVersion
        {
            Id = 1,
            InstitucionId = 1,
            Numero = 1,
            Nombre = "Institución por configurar",
            Siglas = "LOCAL",
            CreadoEn = PlantillasSeed.SeedDate
        });
    }
}

public sealed class PlantillaVersionConfiguration : IEntityTypeConfiguration<PlantillaVersion>
{
    public void Configure(EntityTypeBuilder<PlantillaVersion> builder)
    {
        builder.ToTable("PlantillaVersion", table =>
        {
            table.HasCheckConstraint("CK_PlantillaVersion_Numero", "`Numero` > 0");
            table.HasCheckConstraint("CK_PlantillaVersion_Dimensiones", "`AnchoPt` > 0 AND `AltoPt` > 0");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.AnchoPt).HasPrecision(10, 2);
        builder.Property(x => x.AltoPt).HasPrecision(10, 2);
        builder.Property(x => x.CreadoPorUsuarioId).HasMaxLength(255).IsRequired();
        builder.Property(x => x.CreadoEn).HasColumnType("datetime(6)");
        builder.Property(x => x.NotasCambio).HasColumnType("longtext");
        builder.HasIndex(x => new { x.PlantillaId, x.Numero }).IsUnique();
        builder.HasIndex(x => x.DisenoRecursoId).IsUnique();
        builder.HasIndex(x => x.TipoDocumentoId);
        builder.HasIndex(x => x.InstitucionVersionId);
        builder.HasIndex(x => x.CreadoPorUsuarioId);
        builder.HasOne(x => x.Plantilla).WithMany(x => x.Versiones).HasForeignKey(x => x.PlantillaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.TipoDocumento).WithMany(x => x.Versiones).HasForeignKey(x => x.TipoDocumentoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.InstitucionVersion).WithMany(x => x.Plantillas).HasForeignKey(x => x.InstitucionVersionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.DisenoRecurso).WithOne().HasForeignKey<PlantillaVersion>(x => x.DisenoRecursoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.CreadoPorUsuario).WithMany().HasForeignKey(x => x.CreadoPorUsuarioId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class VariableConfiguration : IEntityTypeConfiguration<Variable>
{
    public void Configure(EntityTypeBuilder<Variable> builder)
    {
        var converter = new ValueConverter<TipoVariable, string>(
            value => value.ToString().ToUpperInvariant(),
            value => Enum.Parse<TipoVariable>(value, true));

        builder.ToTable("Variable", table =>
        {
            table.HasCheckConstraint("CK_Variable_Tipo", "`Tipo` IN ('TEXTO','NUMERO','FECHA','BOOLEANO','IMAGEN','FIRMA','QR')");
            table.HasCheckConstraint("CK_Variable_ConfiguracionJson", "`ConfiguracionJson` IS NULL OR JSON_TYPE(`ConfiguracionJson`) = 'OBJECT'");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.Clave).HasMaxLength(80).IsRequired();
        builder.Property(x => x.Tipo).HasConversion(converter).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Descripcion).HasMaxLength(500);
        builder.Property(x => x.ConfiguracionJson).HasColumnType("json");
        builder.HasIndex(x => x.Clave).IsUnique();
        builder.HasData(
            new Variable { Id = 1, Clave = "NOMBRE", Tipo = TipoVariable.Texto, Descripcion = "Nombre de la persona." },
            new Variable { Id = 2, Clave = "CURSO", Tipo = TipoVariable.Texto, Descripcion = "Nombre del curso." },
            new Variable { Id = 3, Clave = "FECHA", Tipo = TipoVariable.Fecha, Descripcion = "Fecha del documento." },
            new Variable { Id = 4, Clave = "FOLIO", Tipo = TipoVariable.Texto, Descripcion = "Folio del documento." },
            new Variable { Id = 5, Clave = "NUMERO_DOCUMENTO", Tipo = TipoVariable.Texto, Descripcion = "Número institucional del documento." },
            new Variable { Id = 6, Clave = "QR", Tipo = TipoVariable.Qr, Descripcion = "Contenido verificable del código QR." },
            new Variable { Id = 7, Clave = "INSTITUCION", Tipo = TipoVariable.Texto, Descripcion = "Nombre institucional histórico de la publicación (automático)." },
            new Variable { Id = 8, Clave = "SIGLAS_INSTITUCION", Tipo = TipoVariable.Texto, Descripcion = "Siglas institucionales de la publicación (automático)." },
            new Variable { Id = 9, Clave = "TIPO_DOCUMENTO", Tipo = TipoVariable.Texto, Descripcion = "Nombre del tipo fijado en la publicación (automático)." });
    }
}

public sealed class PlantillaVariableConfiguration : IEntityTypeConfiguration<PlantillaVariable>
{
    public void Configure(EntityTypeBuilder<PlantillaVariable> builder)
    {
        builder.ToTable("PlantillaVariable");
        builder.HasKey(x => new { x.PlantillaVersionId, x.VariableId });
        builder.Property(x => x.ValorPredeterminado).HasColumnType("longtext");
        builder.HasIndex(x => x.VariableId);
        builder.HasOne(x => x.PlantillaVersion).WithMany(x => x.Variables).HasForeignKey(x => x.PlantillaVersionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Variable).WithMany(x => x.Plantillas).HasForeignKey(x => x.VariableId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PublicacionPlantillaConfiguration : IEntityTypeConfiguration<PublicacionPlantilla>
{
    public void Configure(EntityTypeBuilder<PublicacionPlantilla> builder)
    {
        builder.ToTable("PublicacionPlantilla");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.PublicadoPorUsuarioId).HasMaxLength(255).IsRequired();
        builder.Property(x => x.PublicadaEn).HasColumnType("datetime(6)");
        builder.HasIndex(x => x.PlantillaVersionId).IsUnique();
        builder.HasOne(x => x.TipoDocumentoVersion).WithMany().HasForeignKey(x => x.TipoDocumentoVersionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.PublicadoPorUsuarioId);
        builder.HasOne(x => x.PlantillaVersion).WithOne(x => x.Publicacion).HasForeignKey<PublicacionPlantilla>(x => x.PlantillaVersionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.PublicadoPorUsuario).WithMany().HasForeignKey(x => x.PublicadoPorUsuarioId).OnDelete(DeleteBehavior.Restrict);
    }
}
