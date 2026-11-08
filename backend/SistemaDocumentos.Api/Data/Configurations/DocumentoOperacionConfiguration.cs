using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaDocumentos.Api.Models.Documentos;

namespace SistemaDocumentos.Api.Data.Configurations;

public sealed class DocumentoOperacionConfiguration : IEntityTypeConfiguration<DocumentoOperacion>
{
    public void Configure(EntityTypeBuilder<DocumentoOperacion> builder)
    {
        builder.ToTable("DocumentoOperacion");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnType("char(36)").ValueGeneratedNever();
        builder.Property(x => x.UsuarioId).HasMaxLength(255).IsRequired();
        builder.Property(x => x.PreparacionProtegida).HasColumnType("longtext").IsRequired();
        builder.Property(x => x.Huella).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Estado).HasMaxLength(32).IsRequired();
        builder.Property(x => x.CreadoEn).HasColumnType("datetime(6)");
        builder.Property(x => x.ExpiraEn).HasColumnType("datetime(6)");
        builder.HasIndex(x => new { x.UsuarioId, x.Estado });
        builder.HasIndex(x => x.DocumentoId).IsUnique();
        builder.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Documento).WithMany().HasForeignKey(x => x.DocumentoId).OnDelete(DeleteBehavior.Restrict);
    }
}
