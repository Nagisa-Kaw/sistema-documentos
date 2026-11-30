using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaDocumentos.Api.Models.Plantillas;

namespace SistemaDocumentos.Api.Data.Configurations;

public sealed class TipoDocumentoVersionConfiguration : IEntityTypeConfiguration<TipoDocumentoVersion>
{
    public void Configure(EntityTypeBuilder<TipoDocumentoVersion> b)
    {
        b.ToTable("TipoDocumentoVersion", t => t.HasCheckConstraint("CK_TipoVersion_Numero", "`Numero` > 0"));
        b.HasKey(x => x.Id);
        b.HasIndex(x => new { x.TipoDocumentoId, x.Numero }).IsUnique();
        b.HasIndex(x => x.Prefijo);
        b.Property(x => x.Nombre).HasMaxLength(100);
        b.Property(x => x.Descripcion).HasMaxLength(500);
        b.Property(x => x.Prefijo).HasMaxLength(40);
        b.Property(x => x.Formato).HasMaxLength(100);
        b.HasOne(x => x.TipoDocumento).WithMany(x => x.Configuraciones).HasForeignKey(x => x.TipoDocumentoId).OnDelete(DeleteBehavior.Restrict);
    }
}
