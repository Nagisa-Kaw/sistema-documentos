using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaDocumentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddDocumentosCore : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Documento",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    PublicacionPlantillaId = table.Column<long>(type: "bigint", nullable: false),
                    CreadoPorUsuarioId = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Estado = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreadoEn = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Documento", x => x.Id);
                    table.CheckConstraint("CK_Documento_Estado", "`Estado` IN ('VIGENTE','VENCIDO','CANCELADO')");
                    table.ForeignKey(
                        name: "FK_Documento_AspNetUsers_CreadoPorUsuarioId",
                        column: x => x.CreadoPorUsuarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Documento_PublicacionPlantilla_PublicacionPlantillaId",
                        column: x => x.PublicacionPlantillaId,
                        principalTable: "PublicacionPlantilla",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "FolioSecuencia",
                columns: table => new
                {
                    TipoDocumentoId = table.Column<long>(type: "bigint", nullable: false),
                    Anio = table.Column<int>(type: "int", nullable: false),
                    UltimoNumero = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FolioSecuencia", x => new { x.TipoDocumentoId, x.Anio });
                    table.CheckConstraint("CK_FolioSecuencia_Anio", "`Anio` >= 2000");
                    table.CheckConstraint("CK_FolioSecuencia_Numero", "`UltimoNumero` > 0");
                    table.ForeignKey(
                        name: "FK_FolioSecuencia_TipoDocumento_TipoDocumentoId",
                        column: x => x.TipoDocumentoId,
                        principalTable: "TipoDocumento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "DocumentoDato",
                columns: table => new
                {
                    DocumentoId = table.Column<long>(type: "bigint", nullable: false),
                    VariableId = table.Column<long>(type: "bigint", nullable: false),
                    Valor = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentoDato", x => new { x.DocumentoId, x.VariableId });
                    table.ForeignKey(
                        name: "FK_DocumentoDato_Documento_DocumentoId",
                        column: x => x.DocumentoId,
                        principalTable: "Documento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DocumentoDato_Variable_VariableId",
                        column: x => x.VariableId,
                        principalTable: "Variable",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "EmisionDocumento",
                columns: table => new
                {
                    DocumentoId = table.Column<long>(type: "bigint", nullable: false),
                    Folio = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CodigoValidacion = table.Column<string>(type: "char(48)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    TokenQr = table.Column<string>(type: "char(64)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    EmitidoEn = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    VenceEl = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    PdfRecursoId = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmisionDocumento", x => x.DocumentoId);
                    table.ForeignKey(
                        name: "FK_EmisionDocumento_Documento_DocumentoId",
                        column: x => x.DocumentoId,
                        principalTable: "Documento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EmisionDocumento_Recurso_PdfRecursoId",
                        column: x => x.PdfRecursoId,
                        principalTable: "Recurso",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Documento_CreadoEn",
                table: "Documento",
                column: "CreadoEn");

            migrationBuilder.CreateIndex(
                name: "IX_Documento_CreadoPorUsuarioId",
                table: "Documento",
                column: "CreadoPorUsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_Documento_PublicacionPlantillaId",
                table: "Documento",
                column: "PublicacionPlantillaId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentoDato_VariableId",
                table: "DocumentoDato",
                column: "VariableId");

            migrationBuilder.CreateIndex(
                name: "IX_EmisionDocumento_CodigoValidacion",
                table: "EmisionDocumento",
                column: "CodigoValidacion",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EmisionDocumento_Folio",
                table: "EmisionDocumento",
                column: "Folio",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EmisionDocumento_PdfRecursoId",
                table: "EmisionDocumento",
                column: "PdfRecursoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EmisionDocumento_TokenQr",
                table: "EmisionDocumento",
                column: "TokenQr",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DocumentoDato");

            migrationBuilder.DropTable(
                name: "EmisionDocumento");

            migrationBuilder.DropTable(
                name: "FolioSecuencia");

            migrationBuilder.DropTable(
                name: "Documento");
        }
    }
}
