using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaDocumentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddUsuariosAdministracionAuditoria : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Resultado",
                table: "Bitacora",
                type: "varchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "Correcto")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "UsuarioIdentificador",
                table: "Bitacora",
                type: "varchar(256)",
                maxLength: 256,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<bool>(
                name: "Activo",
                table: "AspNetUsers",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreadoEnUtc",
                table: "AspNetUsers",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "DebeCambiarPassword",
                table: "AspNetUsers",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "UltimoAccesoUtc",
                table: "AspNetUsers",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "AspNetUsers",
                keyColumn: "Id",
                keyValue: "plantillas-integration-system",
                columns: new[] { "Activo", "CreadoEnUtc", "DebeCambiarPassword", "UltimoAccesoUtc" },
                values: new object[] { false, null, false, null });

            migrationBuilder.Sql("UPDATE `Bitacora` SET `Resultado` = 'Rechazado' WHERE `Accion` = 'CicloVidaIntentoFallido';");

            migrationBuilder.CreateIndex(
                name: "IX_Bitacora_CreadoEn_Id",
                table: "Bitacora",
                columns: new[] { "CreadoEn", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Bitacora_UsuarioId_CreadoEn_Id",
                table: "Bitacora",
                columns: new[] { "UsuarioId", "CreadoEn", "Id" });

            // La FK conserva un índice utilizable durante toda la migración.
            migrationBuilder.DropIndex(name: "IX_Bitacora_UsuarioId", table: "Bitacora");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // No eliminar banderas de seguridad ni snapshots de auditoría automáticamente.
            throw new NotSupportedException("Restaurar conjuntamente MySQL y App_Data desde el respaldo previo; rollback destructivo no permitido.");
        }
    }
}
