using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SistemaDocumentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddInstitucionesTiposDocumentoConfig : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Activo",
                table: "TipoDocumento",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<long>(
                name: "InstitucionId",
                table: "TipoDocumento",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "TipoDocumentoVersionId",
                table: "PublicacionPlantilla",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<bool>(
                name: "Activa",
                table: "Institucion",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateTable(
                name: "TipoDocumentoVersion",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    TipoDocumentoId = table.Column<long>(type: "bigint", nullable: false),
                    Numero = table.Column<int>(type: "int", nullable: false),
                    Nombre = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Descripcion = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Prefijo = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Formato = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreadoEn = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipoDocumentoVersion", x => x.Id);
                    table.CheckConstraint("CK_TipoVersion_Numero", "`Numero` > 0");
                    table.ForeignKey(
                        name: "FK_TipoDocumentoVersion_TipoDocumento_TipoDocumentoId",
                        column: x => x.TipoDocumentoId,
                        principalTable: "TipoDocumento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.UpdateData(
                table: "Institucion",
                keyColumn: "Id",
                keyValue: 1L,
                column: "Activa",
                value: true);

            migrationBuilder.UpdateData(
                table: "TipoDocumento",
                keyColumn: "Id",
                keyValue: 1L,
                columns: new[] { "Activo", "InstitucionId" },
                values: new object[] { true, null });

            migrationBuilder.InsertData(
                table: "Variable",
                columns: new[] { "Id", "Clave", "ConfiguracionJson", "Descripcion", "Tipo" },
                values: new object[,]
                {
                    { 7L, "INSTITUCION", null, "Nombre institucional histórico de la publicación (automático).", "TEXTO" },
                    { 8L, "SIGLAS_INSTITUCION", null, "Siglas institucionales de la publicación (automático).", "TEXTO" },
                    { 9L, "TIPO_DOCUMENTO", null, "Nombre del tipo fijado en la publicación (automático).", "TEXTO" }
                });

            // Preservar primero todos los nombres/descripciones, incluso tipos sin publicaciones.
            migrationBuilder.Sql("""
                INSERT INTO TipoDocumentoVersion (Id,TipoDocumentoId,Numero,Nombre,Descripcion,Prefijo,Formato,CreadoEn)
                SELECT Id,Id,1,Nombre,Descripcion,Codigo,'{PREFIJO}-{AAAA}-{CONSECUTIVO:6}',UTC_TIMESTAMP(6)
                FROM TipoDocumento;
                UPDATE PublicacionPlantilla p JOIN PlantillaVersion v ON v.Id=p.PlantillaVersionId
                SET p.TipoDocumentoVersionId=v.TipoDocumentoId;
                UPDATE TipoDocumento t JOIN (
                    SELECT p.TipoDocumentoId,MIN(i.InstitucionId) AS InstitucionId
                    FROM PlantillaVersion p JOIN InstitucionVersion i ON i.Id=p.InstitucionVersionId
                    GROUP BY p.TipoDocumentoId HAVING COUNT(DISTINCT i.InstitucionId)=1
                ) comprobada ON comprobada.TipoDocumentoId=t.Id SET t.InstitucionId=comprobada.InstitucionId;
                """);
            migrationBuilder.DropColumn(name: "Descripcion", table: "TipoDocumento");
            migrationBuilder.DropColumn(name: "Nombre", table: "TipoDocumento");

            migrationBuilder.CreateIndex(
                name: "IX_TipoDocumento_InstitucionId",
                table: "TipoDocumento",
                column: "InstitucionId");

            migrationBuilder.CreateIndex(
                name: "IX_PublicacionPlantilla_TipoDocumentoVersionId",
                table: "PublicacionPlantilla",
                column: "TipoDocumentoVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_TipoDocumentoVersion_Prefijo",
                table: "TipoDocumentoVersion",
                column: "Prefijo");

            migrationBuilder.CreateIndex(
                name: "IX_TipoDocumentoVersion_TipoDocumentoId_Numero",
                table: "TipoDocumentoVersion",
                columns: new[] { "TipoDocumentoId", "Numero" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_PublicacionPlantilla_TipoDocumentoVersion_TipoDocumentoVersi~",
                table: "PublicacionPlantilla",
                column: "TipoDocumentoVersionId",
                principalTable: "TipoDocumentoVersion",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TipoDocumento_Institucion_InstitucionId",
                table: "TipoDocumento",
                column: "InstitucionId",
                principalTable: "Institucion",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("No se puede eliminar el historial de tipos. Para revertir, restaura el respaldo conjunto previo de MySQL y App_Data con autorización.");
        }
    }
}
