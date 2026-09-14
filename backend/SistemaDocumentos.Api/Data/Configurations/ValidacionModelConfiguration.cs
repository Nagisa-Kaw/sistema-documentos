using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SistemaDocumentos.Api.Models.Documentos;

namespace SistemaDocumentos.Api.Data.Configurations;

public sealed class ValidacionConfiguration : IEntityTypeConfiguration<Validacion>
{
    public void Configure(EntityTypeBuilder<Validacion> builder)
    {
        var resultadoConverter = new ValueConverter<ResultadoValidacion, string>(
            value => value.ToString().ToUpperInvariant(),
            value => Enum.Parse<ResultadoValidacion>(value, true));

        builder.ToTable("Validacion", table =>
            table.HasCheckConstraint("CK_Validacion_Resultado", "`Resultado` IN ('VALIDO','VENCIDO','CANCELADO','REVOCADO','NOENCONTRADO')"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.ConsultadoEn).HasColumnType("datetime(6)").IsRequired();
        builder.Property(x => x.Resultado).HasConversion(resultadoConverter).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Metodo).HasMaxLength(12).IsRequired();
        builder.Property(x => x.IdentificadorHash).HasColumnType("char(64)").IsRequired();
        builder.Property(x => x.Ip).HasMaxLength(45);
        builder.Property(x => x.UserAgent).HasMaxLength(512);
        builder.HasIndex(x => x.DocumentoId);
        builder.HasIndex(x => x.ConsultadoEn);
        builder.HasIndex(x => x.IdentificadorHash);
        builder.HasOne(x => x.Documento).WithMany().HasForeignKey(x => x.DocumentoId).OnDelete(DeleteBehavior.Restrict);
    }
}
