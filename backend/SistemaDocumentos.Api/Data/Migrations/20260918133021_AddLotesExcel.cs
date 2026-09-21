using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaDocumentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddLotesExcel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Lote",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    PublicacionPlantillaId = table.Column<long>(type: "bigint", nullable: false),
                    CreadoPorUsuarioId = table.Column<string>(type: "varchar(255)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreadoEn = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    IniciadoEn = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    FinalizadoEn = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    Estado = table.Column<string>(type: "varchar(24)", maxLength: 24, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SolicitudHash = table.Column<string>(type: "char(64)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Lote", x => x.Id);
                    table.CheckConstraint("CK_Lote_Estado", "`Estado` IN ('Preparado','Procesando','Completado','CompletadoConErrores','Fallido')");
                    table.ForeignKey(
                        name: "FK_Lote_AspNetUsers_CreadoPorUsuarioId",
                        column: x => x.CreadoPorUsuarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Lote_PublicacionPlantilla_PublicacionPlantillaId",
                        column: x => x.PublicacionPlantillaId,
                        principalTable: "PublicacionPlantilla",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "LoteDetalle",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    LoteId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Fila = table.Column<int>(type: "int", nullable: false),
                    Estado = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Error = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DocumentoId = table.Column<long>(type: "bigint", nullable: true),
                    ValoresJson = table.Column<string>(type: "json", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PreparacionJson = table.Column<string>(type: "json", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LoteDetalle", x => x.Id);
                    table.CheckConstraint("CK_LoteDetalle_Estado", "`Estado` IN ('Pendiente','Procesando','Exitoso','Invalido','Fallido')");
                    table.ForeignKey(
                        name: "FK_LoteDetalle_Documento_DocumentoId",
                        column: x => x.DocumentoId,
                        principalTable: "Documento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LoteDetalle_Lote_LoteId",
                        column: x => x.LoteId,
                        principalTable: "Lote",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Lote_CreadoPorUsuarioId_CreadoEn",
                table: "Lote",
                columns: new[] { "CreadoPorUsuarioId", "CreadoEn" });

            migrationBuilder.CreateIndex(
                name: "IX_Lote_PublicacionPlantillaId",
                table: "Lote",
                column: "PublicacionPlantillaId");

            migrationBuilder.CreateIndex(
                name: "IX_LoteDetalle_DocumentoId",
                table: "LoteDetalle",
                column: "DocumentoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LoteDetalle_LoteId_Fila",
                table: "LoteDetalle",
                columns: new[] { "LoteId", "Fila" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LoteDetalle");

            migrationBuilder.DropTable(
                name: "Lote");
        }
    }
}
