using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaDocumentos.Api.Models.Documentos;

namespace SistemaDocumentos.Api.Data.Configurations;

public sealed class DocumentoEstadoHistorialConfiguration : IEntityTypeConfiguration<DocumentoEstadoHistorial>
{
    public void Configure(EntityTypeBuilder<DocumentoEstadoHistorial> b)
    {
        b.ToTable("DocumentoEstadoHistorial", t => t.HasCheckConstraint("CK_Historial_Transicion", "`EstadoAnterior` = 'Vigente' AND `EstadoNuevo` IN ('Cancelado','Revocado')"));
        b.HasKey(x => x.Id);
        // Sin restauración aprobada: a lo sumo una invalidación por documento.
        b.HasIndex(x => x.DocumentoId).IsUnique();
        b.Property(x => x.EstadoAnterior).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.EstadoNuevo).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Motivo).HasMaxLength(40);
        b.Property(x => x.Observacion).HasMaxLength(2000);
        b.Property(x => x.CambiadoPorUsuarioId).HasMaxLength(255);
        b.HasOne(x => x.Documento).WithMany().HasForeignKey(x => x.DocumentoId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.CambiadoPorUsuarioId).OnDelete(DeleteBehavior.Restrict);
    }
}
public sealed class DocumentoRelacionConfiguration : IEntityTypeConfiguration<DocumentoRelacion>
{
    public void Configure(EntityTypeBuilder<DocumentoRelacion> b)
    {
        b.ToTable("DocumentoRelacion", t => t.HasCheckConstraint("CK_Relacion_Distintos", "`DocumentoOrigenId` <> `DocumentoDestinoId`"));
        b.HasKey(x => x.DocumentoOrigenId); // Una cadena, nunca dos sustitutos para el mismo original.
        b.HasIndex(x => x.DocumentoDestinoId).IsUnique();
        b.Property(x => x.TipoRelacion).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.CreadoPorUsuarioId).HasMaxLength(255);
        b.HasOne(x => x.Origen).WithMany().HasForeignKey(x => x.DocumentoOrigenId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Destino).WithMany().HasForeignKey(x => x.DocumentoDestinoId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.CreadoPorUsuarioId).OnDelete(DeleteBehavior.Restrict);
    }
}
public sealed class ReemisionSolicitudConfiguration : IEntityTypeConfiguration<ReemisionSolicitud>
{
    public void Configure(EntityTypeBuilder<ReemisionSolicitud> b)
    {
        b.ToTable("ReemisionSolicitud"); b.HasKey(x => x.Id);
        b.Property(x => x.CreadoPorUsuarioId).HasMaxLength(255);
        b.Property(x => x.SolicitudHash).HasColumnType("char(64)");
        b.Property(x => x.Motivo).HasMaxLength(40);
        b.Property(x => x.Observacion).HasMaxLength(2000);
        b.Property(x => x.PreparacionJson).HasColumnType("json");
        b.HasIndex(x => x.DocumentoDestinoId).IsUnique();
        b.HasOne(x => x.Origen).WithMany().HasForeignKey(x => x.DocumentoOrigenId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Destino).WithMany().HasForeignKey(x => x.DocumentoDestinoId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.CreadoPorUsuarioId).OnDelete(DeleteBehavior.Restrict);
    }
}
