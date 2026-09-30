using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaDocumentos.Api.Models.Documentos;

namespace SistemaDocumentos.Api.Data.Configurations;

public sealed class LoteConfiguration : IEntityTypeConfiguration<Lote>
{
    public void Configure(EntityTypeBuilder<Lote> b)
    {
        b.ToTable("Lote", t => t.HasCheckConstraint("CK_Lote_Estado", "`Estado` IN ('Preparado','Procesando','Pausado','Cancelado','Completado','CompletadoConErrores','Fallido')"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Estado).HasMaxLength(24);
        b.Property(x => x.SolicitudHash).HasColumnType("char(64)");
        b.Property(x => x.ArchivoNombre).HasMaxLength(200);
        b.Property(x => x.ArchivoSha256).HasColumnType("char(64)");
        b.HasIndex(x => new { x.Estado, x.UltimaAsignacionEn });
        b.HasOne(x => x.PublicacionPlantilla).WithMany().HasForeignKey(x => x.PublicacionPlantillaId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.CreadoPorUsuario).WithMany().HasForeignKey(x => x.CreadoPorUsuarioId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.CreadoPorUsuarioId, x.CreadoEn });
    }
}

public sealed class LoteDetalleConfiguration : IEntityTypeConfiguration<LoteDetalle>
{
    public void Configure(EntityTypeBuilder<LoteDetalle> b)
    {
        b.ToTable("LoteDetalle", t => t.HasCheckConstraint("CK_LoteDetalle_Estado", "`Estado` IN ('Pendiente','Procesando','Exitoso','Invalido','Fallido','Cancelado')"));
        b.HasKey(x => x.Id);
        b.HasIndex(x => new { x.LoteId, x.Fila }).IsUnique();
        b.HasIndex(x => x.DocumentoId).IsUnique();
        b.HasIndex(x => new { x.LoteId, x.Estado, x.LeaseHasta });
        b.Property(x => x.Estado).HasMaxLength(20);
        b.Property(x => x.Error).HasMaxLength(2000);
        b.Property(x => x.ValoresJson).HasColumnType("json");
        b.Property(x => x.PreparacionJson).HasColumnType("json");
        b.HasOne(x => x.Lote).WithMany(x => x.Detalles).HasForeignKey(x => x.LoteId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Documento).WithMany().HasForeignKey(x => x.DocumentoId).OnDelete(DeleteBehavior.Restrict);
    }
}
