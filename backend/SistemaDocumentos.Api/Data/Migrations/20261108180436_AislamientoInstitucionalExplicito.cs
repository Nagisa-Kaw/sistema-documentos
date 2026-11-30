using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaDocumentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AislamientoInstitucionalExplicito : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "InstitucionId",
                table: "DocumentoOperacion",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "InstitucionId",
                table: "Documento",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "AccesoGlobalInstitucional",
                table: "AspNetUsers",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<long>(
                name: "InstitucionId",
                table: "AspNetUsers",
                type: "bigint",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "AspNetUsers",
                keyColumn: "Id",
                keyValue: "plantillas-integration-system",
                columns: new[] { "AccesoGlobalInstitucional", "InstitucionId" },
                values: new object[] { false, null });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentoOperacion_InstitucionId",
                table: "DocumentoOperacion",
                column: "InstitucionId");

            migrationBuilder.CreateIndex(
                name: "IX_Documento_InstitucionId",
                table: "Documento",
                column: "InstitucionId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_InstitucionId",
                table: "AspNetUsers",
                column: "InstitucionId");

            migrationBuilder.AddForeignKey(
                name: "FK_AspNetUsers_Institucion_InstitucionId",
                table: "AspNetUsers",
                column: "InstitucionId",
                principalTable: "Institucion",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Documento_Institucion_InstitucionId",
                table: "Documento",
                column: "InstitucionId",
                principalTable: "Institucion",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DocumentoOperacion_Institucion_InstitucionId",
                table: "DocumentoOperacion",
                column: "InstitucionId",
                principalTable: "Institucion",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // A downgrade must never erase classifications or explicit grants.
            migrationBuilder.Sql("""
                CREATE TEMPORARY TABLE `__sdoc_institution_rollback_guard` (`Assigned` int NOT NULL CHECK (`Assigned` = 0));
                INSERT INTO `__sdoc_institution_rollback_guard` (`Assigned`)
                SELECT 1 WHERE EXISTS (SELECT 1 FROM `Documento` WHERE `InstitucionId` IS NOT NULL)
                  OR EXISTS (SELECT 1 FROM `DocumentoOperacion` WHERE `InstitucionId` IS NOT NULL)
                  OR EXISTS (SELECT 1 FROM `AspNetUsers` WHERE `InstitucionId` IS NOT NULL OR `AccesoGlobalInstitucional` = 1);
                DROP TEMPORARY TABLE `__sdoc_institution_rollback_guard`;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_AspNetUsers_Institucion_InstitucionId",
                table: "AspNetUsers");

            migrationBuilder.DropForeignKey(
                name: "FK_Documento_Institucion_InstitucionId",
                table: "Documento");

            migrationBuilder.DropForeignKey(
                name: "FK_DocumentoOperacion_Institucion_InstitucionId",
                table: "DocumentoOperacion");

            migrationBuilder.DropIndex(
                name: "IX_DocumentoOperacion_InstitucionId",
                table: "DocumentoOperacion");

            migrationBuilder.DropIndex(
                name: "IX_Documento_InstitucionId",
                table: "Documento");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_InstitucionId",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "InstitucionId",
                table: "DocumentoOperacion");

            migrationBuilder.DropColumn(
                name: "InstitucionId",
                table: "Documento");

            migrationBuilder.DropColumn(
                name: "AccesoGlobalInstitucional",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "InstitucionId",
                table: "AspNetUsers");
        }
    }
}
