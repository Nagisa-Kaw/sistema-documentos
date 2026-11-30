using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaDocumentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddLotesBackground : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_LoteDetalle_Estado",
                table: "LoteDetalle");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Lote_Estado",
                table: "Lote");

            migrationBuilder.AddColumn<DateTime>(
                name: "FinalizadoEn",
                table: "LoteDetalle",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "IniciadoEn",
                table: "LoteDetalle",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Intentos",
                table: "LoteDetalle",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "LeaseHasta",
                table: "LoteDetalle",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProcesamientoToken",
                table: "LoteDetalle",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<DateTime>(
                name: "ProximoIntentoEn",
                table: "LoteDetalle",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Reintentable",
                table: "LoteDetalle",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<long>(
                name: "ArchivoBytes",
                table: "Lote",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ArchivoNombre",
                table: "Lote",
                type: "varchar(200)",
                maxLength: 200,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ArchivoSha256",
                table: "Lote",
                type: "char(64)",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "UltimaAsignacionEn",
                table: "Lote",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_LoteDetalle_LoteId_Estado_LeaseHasta",
                table: "LoteDetalle",
                columns: new[] { "LoteId", "Estado", "LeaseHasta" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_LoteDetalle_Estado",
                table: "LoteDetalle",
                sql: "`Estado` IN ('Pendiente','Procesando','Exitoso','Invalido','Fallido','Cancelado')");

            migrationBuilder.CreateIndex(
                name: "IX_Lote_Estado_UltimaAsignacionEn",
                table: "Lote",
                columns: new[] { "Estado", "UltimaAsignacionEn" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Lote_Estado",
                table: "Lote",
                sql: "`Estado` IN ('Preparado','Procesando','Pausado','Cancelado','Completado','CompletadoConErrores','Fallido')");

            // Los lotes del coordinador antiguo no se encolan automáticamente al
            // instalar el worker. El propietario decide expresamente reanudarlos.
            migrationBuilder.Sql("UPDATE Lote l SET l.Estado='Pausado' WHERE l.Estado='Procesando' AND EXISTS (SELECT 1 FROM LoteDetalle d WHERE d.LoteId=l.Id AND d.Estado IN ('Pendiente','Procesando'));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_LoteDetalle_LoteId_Estado_LeaseHasta",
                table: "LoteDetalle");

            migrationBuilder.DropCheckConstraint(
                name: "CK_LoteDetalle_Estado",
                table: "LoteDetalle");

            migrationBuilder.DropIndex(
                name: "IX_Lote_Estado_UltimaAsignacionEn",
                table: "Lote");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Lote_Estado",
                table: "Lote");

            migrationBuilder.DropColumn(
                name: "FinalizadoEn",
                table: "LoteDetalle");

            migrationBuilder.DropColumn(
                name: "IniciadoEn",
                table: "LoteDetalle");

            migrationBuilder.DropColumn(
                name: "Intentos",
                table: "LoteDetalle");

            migrationBuilder.DropColumn(
                name: "LeaseHasta",
                table: "LoteDetalle");

            migrationBuilder.DropColumn(
                name: "ProcesamientoToken",
                table: "LoteDetalle");

            migrationBuilder.DropColumn(
                name: "ProximoIntentoEn",
                table: "LoteDetalle");

            migrationBuilder.DropColumn(
                name: "Reintentable",
                table: "LoteDetalle");

            migrationBuilder.DropColumn(
                name: "ArchivoBytes",
                table: "Lote");

            migrationBuilder.DropColumn(
                name: "ArchivoNombre",
                table: "Lote");

            migrationBuilder.DropColumn(
                name: "ArchivoSha256",
                table: "Lote");

            migrationBuilder.DropColumn(
                name: "UltimaAsignacionEn",
                table: "Lote");

            migrationBuilder.AddCheckConstraint(
                name: "CK_LoteDetalle_Estado",
                table: "LoteDetalle",
                sql: "`Estado` IN ('Pendiente','Procesando','Exitoso','Invalido','Fallido')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Lote_Estado",
                table: "Lote",
                sql: "`Estado` IN ('Preparado','Procesando','Completado','CompletadoConErrores','Fallido')");
        }
    }
}
