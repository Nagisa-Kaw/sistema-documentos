using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaDocumentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCicloVidaDocumentos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DocumentoEstadoHistorial",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    DocumentoId = table.Column<long>(type: "bigint", nullable: false),
                    EstadoAnterior = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    EstadoNuevo = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Motivo = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Observacion = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CambiadoPorUsuarioId = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CambiadoEn = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentoEstadoHistorial", x => x.Id);
                    table.CheckConstraint("CK_Historial_Transicion", "`EstadoAnterior` = 'Vigente' AND `EstadoNuevo` IN ('Cancelado','Revocado')");
                    table.ForeignKey(
                        name: "FK_DocumentoEstadoHistorial_AspNetUsers_CambiadoPorUsuarioId",
                        column: x => x.CambiadoPorUsuarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentoEstadoHistorial_Documento_DocumentoId",
                        column: x => x.DocumentoId,
                        principalTable: "Documento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "DocumentoRelacion",
                columns: table => new
                {
                    DocumentoOrigenId = table.Column<long>(type: "bigint", nullable: false),
                    DocumentoDestinoId = table.Column<long>(type: "bigint", nullable: false),
                    TipoRelacion = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreadoEn = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreadoPorUsuarioId = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentoRelacion", x => x.DocumentoOrigenId);
                    table.CheckConstraint("CK_Relacion_Distintos", "`DocumentoOrigenId` <> `DocumentoDestinoId`");
                    table.ForeignKey(
                        name: "FK_DocumentoRelacion_AspNetUsers_CreadoPorUsuarioId",
                        column: x => x.CreadoPorUsuarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentoRelacion_Documento_DocumentoDestinoId",
                        column: x => x.DocumentoDestinoId,
                        principalTable: "Documento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentoRelacion_Documento_DocumentoOrigenId",
                        column: x => x.DocumentoOrigenId,
                        principalTable: "Documento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "ReemisionSolicitud",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    DocumentoOrigenId = table.Column<long>(type: "bigint", nullable: false),
                    CreadoPorUsuarioId = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SolicitudHash = table.Column<string>(type: "char(64)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CancelarOriginal = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Motivo = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Observacion = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PreparacionJson = table.Column<string>(type: "json", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreadoEn = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ExpiraEn = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    DocumentoDestinoId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReemisionSolicitud", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReemisionSolicitud_AspNetUsers_CreadoPorUsuarioId",
                        column: x => x.CreadoPorUsuarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReemisionSolicitud_Documento_DocumentoDestinoId",
                        column: x => x.DocumentoDestinoId,
                        principalTable: "Documento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReemisionSolicitud_Documento_DocumentoOrigenId",
                        column: x => x.DocumentoOrigenId,
                        principalTable: "Documento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentoEstadoHistorial_CambiadoPorUsuarioId",
                table: "DocumentoEstadoHistorial",
                column: "CambiadoPorUsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentoEstadoHistorial_DocumentoId",
                table: "DocumentoEstadoHistorial",
                column: "DocumentoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DocumentoRelacion_CreadoPorUsuarioId",
                table: "DocumentoRelacion",
                column: "CreadoPorUsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentoRelacion_DocumentoDestinoId",
                table: "DocumentoRelacion",
                column: "DocumentoDestinoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReemisionSolicitud_CreadoPorUsuarioId",
                table: "ReemisionSolicitud",
                column: "CreadoPorUsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_ReemisionSolicitud_DocumentoDestinoId",
                table: "ReemisionSolicitud",
                column: "DocumentoDestinoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReemisionSolicitud_DocumentoOrigenId",
                table: "ReemisionSolicitud",
                column: "DocumentoOrigenId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DocumentoEstadoHistorial");

            migrationBuilder.DropTable(
                name: "DocumentoRelacion");

            migrationBuilder.DropTable(
                name: "ReemisionSolicitud");
        }
    }
}
