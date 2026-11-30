using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SistemaDocumentos.Api.Models.Documentos;

namespace SistemaDocumentos.Api.Data.Configurations;

public sealed class DocumentoConfiguration : IEntityTypeConfiguration<Documento>
{
    public void Configure(EntityTypeBuilder<Documento> builder)
    {
        var estadoConverter = new ValueConverter<EstadoDocumento, string>(
            value => value.ToString().ToUpperInvariant(),
            value => Enum.Parse<EstadoDocumento>(value, true));

        builder.ToTable("Documento", table =>
            table.HasCheckConstraint("CK_Documento_Estado", "`Estado` IN ('VIGENTE','VENCIDO','CANCELADO','REVOCADO')"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.CreadoPorUsuarioId).HasMaxLength(255).IsRequired();
        builder.Property(x => x.Estado).HasConversion(estadoConverter).HasMaxLength(20).IsRequired();
        builder.Property(x => x.CreadoEn).HasColumnType("datetime(6)");
        builder.HasIndex(x => x.PublicacionPlantillaId);
        builder.HasIndex(x => x.CreadoPorUsuarioId);
        builder.HasIndex(x => x.CreadoEn);
        builder.HasOne(x => x.PublicacionPlantilla).WithMany().HasForeignKey(x => x.PublicacionPlantillaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.CreadoPorUsuario).WithMany().HasForeignKey(x => x.CreadoPorUsuarioId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class DocumentoDatoConfiguration : IEntityTypeConfiguration<DocumentoDato>
{
    public void Configure(EntityTypeBuilder<DocumentoDato> builder)
    {
        builder.ToTable("DocumentoDato");
        builder.HasKey(x => new { x.DocumentoId, x.VariableId });
        builder.Property(x => x.Valor).HasColumnType("longtext");
        builder.HasIndex(x => x.VariableId);
        builder.HasOne(x => x.Documento).WithMany(x => x.Datos).HasForeignKey(x => x.DocumentoId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Variable).WithMany().HasForeignKey(x => x.VariableId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class EmisionDocumentoConfiguration : IEntityTypeConfiguration<EmisionDocumento>
{
    public void Configure(EntityTypeBuilder<EmisionDocumento> builder)
    {
        builder.ToTable("EmisionDocumento");
        builder.HasKey(x => x.DocumentoId);
        builder.Property(x => x.Folio).HasMaxLength(80).IsRequired();
        builder.Property(x => x.CodigoValidacion).HasColumnType("char(48)").IsRequired();
        builder.Property(x => x.TokenQr).HasColumnType("char(64)").IsRequired();
        builder.Property(x => x.EmitidoEn).HasColumnType("datetime(6)");
        builder.HasIndex(x => new { x.EmitidoEn, x.DocumentoId });
        builder.Property(x => x.VenceEl).HasColumnType("datetime(6)");
        builder.HasIndex(x => x.Folio).IsUnique();
        builder.HasIndex(x => x.CodigoValidacion).IsUnique();
        builder.HasIndex(x => x.TokenQr).IsUnique();
        builder.HasIndex(x => x.PdfRecursoId).IsUnique();
        builder.HasOne(x => x.Documento).WithOne(x => x.Emision).HasForeignKey<EmisionDocumento>(x => x.DocumentoId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.PdfRecurso).WithOne().HasForeignKey<EmisionDocumento>(x => x.PdfRecursoId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class FolioSecuenciaConfiguration : IEntityTypeConfiguration<FolioSecuencia>
{
    public void Configure(EntityTypeBuilder<FolioSecuencia> builder)
    {
        builder.ToTable("FolioSecuencia", table =>
        {
            table.HasCheckConstraint("CK_FolioSecuencia_Anio", "`Anio` >= 2000");
            table.HasCheckConstraint("CK_FolioSecuencia_Numero", "`UltimoNumero` > 0");
        });
        builder.HasKey(x => new { x.TipoDocumentoId, x.Anio });
        builder.Property(x => x.UltimoNumero).IsRequired();
        builder.HasOne(x => x.TipoDocumento).WithMany().HasForeignKey(x => x.TipoDocumentoId).OnDelete(DeleteBehavior.Restrict);
    }
}
