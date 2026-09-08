using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SistemaDocumentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPlantillasCore : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Institucion",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    CreadoEn = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Institucion", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Plantilla",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Nombre = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Descripcion = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreadoPorUsuarioId = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreadoEn = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Plantilla", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Plantilla_AspNetUsers_CreadoPorUsuarioId",
                        column: x => x.CreadoPorUsuarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Recurso",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    NombreOriginal = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Uri = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Mime = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Bytes = table.Column<long>(type: "bigint", nullable: false),
                    Sha256 = table.Column<string>(type: "char(64)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreadoEn = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Recurso", x => x.Id);
                    table.CheckConstraint("CK_Recurso_Bytes", "`Bytes` >= 0");
                    table.CheckConstraint("CK_Recurso_NombreOriginal", "CHAR_LENGTH(TRIM(`NombreOriginal`)) > 0");
                    table.CheckConstraint("CK_Recurso_Uri", "CHAR_LENGTH(TRIM(`Uri`)) > 0 AND LOCATE('?', `Uri`) = 0 AND LOCATE('#', `Uri`) = 0");
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "TipoDocumento",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Codigo = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Nombre = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Descripcion = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipoDocumento", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Variable",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Clave = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Tipo = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Descripcion = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ConfiguracionJson = table.Column<string>(type: "json", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Variable", x => x.Id);
                    table.CheckConstraint("CK_Variable_ConfiguracionJson", "`ConfiguracionJson` IS NULL OR JSON_TYPE(`ConfiguracionJson`) = 'OBJECT'");
                    table.CheckConstraint("CK_Variable_Tipo", "`Tipo` IN ('TEXTO','NUMERO','FECHA','BOOLEANO','IMAGEN','FIRMA','QR')");
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "InstitucionVersion",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    InstitucionId = table.Column<long>(type: "bigint", nullable: false),
                    Numero = table.Column<int>(type: "int", nullable: false),
                    Nombre = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Siglas = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Direccion = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Correo = table.Column<string>(type: "varchar(254)", maxLength: 254, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Telefono = table.Column<string>(type: "varchar(25)", maxLength: 25, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    LogoRecursoId = table.Column<long>(type: "bigint", nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InstitucionVersion", x => x.Id);
                    table.CheckConstraint("CK_InstitucionVersion_Numero", "`Numero` > 0");
                    table.ForeignKey(
                        name: "FK_InstitucionVersion_Institucion_InstitucionId",
                        column: x => x.InstitucionId,
                        principalTable: "Institucion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InstitucionVersion_Recurso_LogoRecursoId",
                        column: x => x.LogoRecursoId,
                        principalTable: "Recurso",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PlantillaVersion",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    PlantillaId = table.Column<long>(type: "bigint", nullable: false),
                    Numero = table.Column<int>(type: "int", nullable: false),
                    TipoDocumentoId = table.Column<long>(type: "bigint", nullable: false),
                    InstitucionVersionId = table.Column<long>(type: "bigint", nullable: false),
                    DisenoRecursoId = table.Column<long>(type: "bigint", nullable: false),
                    AnchoPt = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    AltoPt = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    CreadoPorUsuarioId = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreadoEn = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    NotasCambio = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlantillaVersion", x => x.Id);
                    table.CheckConstraint("CK_PlantillaVersion_Dimensiones", "`AnchoPt` > 0 AND `AltoPt` > 0");
                    table.CheckConstraint("CK_PlantillaVersion_Numero", "`Numero` > 0");
                    table.ForeignKey(
                        name: "FK_PlantillaVersion_AspNetUsers_CreadoPorUsuarioId",
                        column: x => x.CreadoPorUsuarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlantillaVersion_InstitucionVersion_InstitucionVersionId",
                        column: x => x.InstitucionVersionId,
                        principalTable: "InstitucionVersion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlantillaVersion_Plantilla_PlantillaId",
                        column: x => x.PlantillaId,
                        principalTable: "Plantilla",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlantillaVersion_Recurso_DisenoRecursoId",
                        column: x => x.DisenoRecursoId,
                        principalTable: "Recurso",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlantillaVersion_TipoDocumento_TipoDocumentoId",
                        column: x => x.TipoDocumentoId,
                        principalTable: "TipoDocumento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PlantillaVariable",
                columns: table => new
                {
                    PlantillaVersionId = table.Column<long>(type: "bigint", nullable: false),
                    VariableId = table.Column<long>(type: "bigint", nullable: false),
                    Obligatoria = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    ValorPredeterminado = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlantillaVariable", x => new { x.PlantillaVersionId, x.VariableId });
                    table.ForeignKey(
                        name: "FK_PlantillaVariable_PlantillaVersion_PlantillaVersionId",
                        column: x => x.PlantillaVersionId,
                        principalTable: "PlantillaVersion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlantillaVariable_Variable_VariableId",
                        column: x => x.VariableId,
                        principalTable: "Variable",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PublicacionPlantilla",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    PlantillaVersionId = table.Column<long>(type: "bigint", nullable: false),
                    PublicadoPorUsuarioId = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PublicadaEn = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Activa = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PublicacionPlantilla", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PublicacionPlantilla_AspNetUsers_PublicadoPorUsuarioId",
                        column: x => x.PublicadoPorUsuarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PublicacionPlantilla_PlantillaVersion_PlantillaVersionId",
                        column: x => x.PlantillaVersionId,
                        principalTable: "PlantillaVersion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.InsertData(
                table: "AspNetUsers",
                columns: new[] { "Id", "AccessFailedCount", "ConcurrencyStamp", "Email", "EmailConfirmed", "LockoutEnabled", "LockoutEnd", "NormalizedEmail", "NormalizedUserName", "PasswordHash", "PhoneNumber", "PhoneNumberConfirmed", "SecurityStamp", "TwoFactorEnabled", "UserName" },
                values: new object[] { "plantillas-integration-system", 0, "plantillas-integration-concurrency-stamp", null, false, true, null, null, "INTEGRACION.PLANTILLAS", null, null, false, "plantillas-integration-security-stamp", false, "integracion.plantillas" });

            migrationBuilder.InsertData(
                table: "Institucion",
                columns: new[] { "Id", "CreadoEn" },
                values: new object[] { 1L, new DateTime(2026, 9, 8, 0, 0, 0, 0, DateTimeKind.Utc) });

            migrationBuilder.InsertData(
                table: "TipoDocumento",
                columns: new[] { "Id", "Codigo", "Descripcion", "Nombre" },
                values: new object[] { 1L, "CONSTANCIA", "Catálogo inicial para el editor de plantillas.", "Constancia" });

            migrationBuilder.InsertData(
                table: "Variable",
                columns: new[] { "Id", "Clave", "ConfiguracionJson", "Descripcion", "Tipo" },
                values: new object[,]
                {
                    { 1L, "NOMBRE", null, "Nombre de la persona.", "TEXTO" },
                    { 2L, "CURSO", null, "Nombre del curso.", "TEXTO" },
                    { 3L, "FECHA", null, "Fecha del documento.", "FECHA" },
                    { 4L, "FOLIO", null, "Folio del documento.", "TEXTO" },
                    { 5L, "NUMERO_DOCUMENTO", null, "Número institucional del documento.", "TEXTO" },
                    { 6L, "QR", null, "Contenido verificable del código QR.", "QR" }
                });

            migrationBuilder.InsertData(
                table: "InstitucionVersion",
                columns: new[] { "Id", "Correo", "CreadoEn", "Direccion", "InstitucionId", "LogoRecursoId", "Nombre", "Numero", "Siglas", "Telefono" },
                values: new object[] { 1L, null, new DateTime(2026, 9, 8, 0, 0, 0, 0, DateTimeKind.Utc), null, 1L, null, "Institución por configurar", 1, "LOCAL", null });

            migrationBuilder.CreateIndex(
                name: "IX_InstitucionVersion_InstitucionId_Numero",
                table: "InstitucionVersion",
                columns: new[] { "InstitucionId", "Numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InstitucionVersion_LogoRecursoId",
                table: "InstitucionVersion",
                column: "LogoRecursoId");

            migrationBuilder.CreateIndex(
                name: "IX_Plantilla_CreadoEn",
                table: "Plantilla",
                column: "CreadoEn");

            migrationBuilder.CreateIndex(
                name: "IX_Plantilla_CreadoPorUsuarioId",
                table: "Plantilla",
                column: "CreadoPorUsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_PlantillaVariable_VariableId",
                table: "PlantillaVariable",
                column: "VariableId");

            migrationBuilder.CreateIndex(
                name: "IX_PlantillaVersion_CreadoPorUsuarioId",
                table: "PlantillaVersion",
                column: "CreadoPorUsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_PlantillaVersion_DisenoRecursoId",
                table: "PlantillaVersion",
                column: "DisenoRecursoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlantillaVersion_InstitucionVersionId",
                table: "PlantillaVersion",
                column: "InstitucionVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_PlantillaVersion_PlantillaId_Numero",
                table: "PlantillaVersion",
                columns: new[] { "PlantillaId", "Numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlantillaVersion_TipoDocumentoId",
                table: "PlantillaVersion",
                column: "TipoDocumentoId");

            migrationBuilder.CreateIndex(
                name: "IX_PublicacionPlantilla_PlantillaVersionId",
                table: "PublicacionPlantilla",
                column: "PlantillaVersionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PublicacionPlantilla_PublicadoPorUsuarioId",
                table: "PublicacionPlantilla",
                column: "PublicadoPorUsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_Recurso_Uri",
                table: "Recurso",
                column: "Uri",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TipoDocumento_Codigo",
                table: "TipoDocumento",
                column: "Codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Variable_Clave",
                table: "Variable",
                column: "Clave",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlantillaVariable");

            migrationBuilder.DropTable(
                name: "PublicacionPlantilla");

            migrationBuilder.DropTable(
                name: "Variable");

            migrationBuilder.DropTable(
                name: "PlantillaVersion");

            migrationBuilder.DropTable(
                name: "InstitucionVersion");

            migrationBuilder.DropTable(
                name: "Plantilla");

            migrationBuilder.DropTable(
                name: "TipoDocumento");

            migrationBuilder.DropTable(
                name: "Institucion");

            migrationBuilder.DropTable(
                name: "Recurso");

            migrationBuilder.DeleteData(
                table: "AspNetUsers",
                keyColumn: "Id",
                keyValue: "plantillas-integration-system");
        }
    }
}
