using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaDocumentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddFirmantesInstitucionales : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Bitacora",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    UsuarioId = table.Column<string>(type: "varchar(255)", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Accion = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Entidad = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    EntidadId = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Detalle = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreadoEn = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    IP = table.Column<string>(type: "varchar(45)", maxLength: 45, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DatosAnteriores = table.Column<string>(type: "json", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DatosNuevos = table.Column<string>(type: "json", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Bitacora", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Bitacora_AspNetUsers_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Persona",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    CreadoEn = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Persona", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PersonaVersion",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    PersonaId = table.Column<long>(type: "bigint", nullable: false),
                    Numero = table.Column<int>(type: "int", nullable: false),
                    Nombre = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ApellidoPaterno = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ApellidoMaterno = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Tratamiento = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreadoEn = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PersonaVersion", x => x.Id);
                    table.CheckConstraint("CK_PersonaVersion_Numero", "`Numero` > 0");
                    table.ForeignKey(
                        name: "FK_PersonaVersion_Persona_PersonaId",
                        column: x => x.PersonaId,
                        principalTable: "Persona",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Firmante",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    PersonaVersionId = table.Column<long>(type: "bigint", nullable: false),
                    InstitucionVersionId = table.Column<long>(type: "bigint", nullable: false),
                    Cargo = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Inicio = table.Column<DateOnly>(type: "date", nullable: false),
                    Fin = table.Column<DateOnly>(type: "date", nullable: true),
                    Activo = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Firmante", x => x.Id);
                    table.CheckConstraint("CK_Firmante_Vigencia", "`Fin` IS NULL OR `Fin` >= `Inicio`");
                    table.ForeignKey(
                        name: "FK_Firmante_InstitucionVersion_InstitucionVersionId",
                        column: x => x.InstitucionVersionId,
                        principalTable: "InstitucionVersion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Firmante_PersonaVersion_PersonaVersionId",
                        column: x => x.PersonaVersionId,
                        principalTable: "PersonaVersion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Firma",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    FirmanteId = table.Column<long>(type: "bigint", nullable: false),
                    Numero = table.Column<int>(type: "int", nullable: false),
                    RecursoId = table.Column<long>(type: "bigint", nullable: false),
                    SelloRecursoId = table.Column<long>(type: "bigint", nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Firma", x => x.Id);
                    table.CheckConstraint("CK_Firma_Numero", "`Numero` > 0");
                    table.ForeignKey(
                        name: "FK_Firma_Firmante_FirmanteId",
                        column: x => x.FirmanteId,
                        principalTable: "Firmante",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Firma_Recurso_RecursoId",
                        column: x => x.RecursoId,
                        principalTable: "Recurso",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Firma_Recurso_SelloRecursoId",
                        column: x => x.SelloRecursoId,
                        principalTable: "Recurso",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "DocumentoFirma",
                columns: table => new
                {
                    DocumentoId = table.Column<long>(type: "bigint", nullable: false),
                    Marcador = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    FirmaId = table.Column<long>(type: "bigint", nullable: false),
                    Orden = table.Column<int>(type: "int", nullable: false),
                    AplicadoEn = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentoFirma", x => new { x.DocumentoId, x.Marcador });
                    table.CheckConstraint("CK_DocumentoFirma_Orden", "`Orden` > 0");
                    table.ForeignKey(
                        name: "FK_DocumentoFirma_Documento_DocumentoId",
                        column: x => x.DocumentoId,
                        principalTable: "Documento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentoFirma_Firma_FirmaId",
                        column: x => x.FirmaId,
                        principalTable: "Firma",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PlantillaFirmante",
                columns: table => new
                {
                    PlantillaVersionId = table.Column<long>(type: "bigint", nullable: false),
                    Marcador = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    FirmaId = table.Column<long>(type: "bigint", nullable: false),
                    Orden = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlantillaFirmante", x => new { x.PlantillaVersionId, x.Marcador });
                    table.ForeignKey(
                        name: "FK_PlantillaFirmante_Firma_FirmaId",
                        column: x => x.FirmaId,
                        principalTable: "Firma",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlantillaFirmante_PlantillaVersion_PlantillaVersionId",
                        column: x => x.PlantillaVersionId,
                        principalTable: "PlantillaVersion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Bitacora_Entidad_EntidadId_CreadoEn",
                table: "Bitacora",
                columns: new[] { "Entidad", "EntidadId", "CreadoEn" });

            migrationBuilder.CreateIndex(
                name: "IX_Bitacora_UsuarioId",
                table: "Bitacora",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentoFirma_DocumentoId_Orden",
                table: "DocumentoFirma",
                columns: new[] { "DocumentoId", "Orden" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DocumentoFirma_FirmaId",
                table: "DocumentoFirma",
                column: "FirmaId");

            migrationBuilder.CreateIndex(
                name: "IX_Firma_FirmanteId_Numero",
                table: "Firma",
                columns: new[] { "FirmanteId", "Numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Firma_RecursoId",
                table: "Firma",
                column: "RecursoId");

            migrationBuilder.CreateIndex(
                name: "IX_Firma_SelloRecursoId",
                table: "Firma",
                column: "SelloRecursoId");

            migrationBuilder.CreateIndex(
                name: "IX_Firmante_InstitucionVersionId",
                table: "Firmante",
                column: "InstitucionVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_Firmante_PersonaVersionId",
                table: "Firmante",
                column: "PersonaVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_PersonaVersion_PersonaId_Numero",
                table: "PersonaVersion",
                columns: new[] { "PersonaId", "Numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlantillaFirmante_FirmaId",
                table: "PlantillaFirmante",
                column: "FirmaId");

            migrationBuilder.CreateIndex(
                name: "IX_PlantillaFirmante_PlantillaVersionId_Orden",
                table: "PlantillaFirmante",
                columns: new[] { "PlantillaVersionId", "Orden" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Bitacora");

            migrationBuilder.DropTable(
                name: "DocumentoFirma");

            migrationBuilder.DropTable(
                name: "PlantillaFirmante");

            migrationBuilder.DropTable(
                name: "Firma");

            migrationBuilder.DropTable(
                name: "Firmante");

            migrationBuilder.DropTable(
                name: "PersonaVersion");

            migrationBuilder.DropTable(
                name: "Persona");
        }
    }
}
