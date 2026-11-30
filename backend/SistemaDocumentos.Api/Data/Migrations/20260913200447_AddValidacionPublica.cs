using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaDocumentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddValidacionPublica : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Documento_Estado",
                table: "Documento");

            migrationBuilder.CreateTable(
                name: "Validacion",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    DocumentoId = table.Column<long>(type: "bigint", nullable: true),
                    ConsultadoEn = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Resultado = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Metodo = table.Column<string>(type: "varchar(12)", maxLength: 12, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    IdentificadorHash = table.Column<string>(type: "char(64)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Ip = table.Column<string>(type: "varchar(45)", maxLength: 45, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    UserAgent = table.Column<string>(type: "varchar(512)", maxLength: 512, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Validacion", x => x.Id);
                    table.CheckConstraint("CK_Validacion_Resultado", "`Resultado` IN ('VALIDO','VENCIDO','CANCELADO','REVOCADO','NOENCONTRADO')");
                    table.ForeignKey(
                        name: "FK_Validacion_Documento_DocumentoId",
                        column: x => x.DocumentoId,
                        principalTable: "Documento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Documento_Estado",
                table: "Documento",
                sql: "`Estado` IN ('VIGENTE','VENCIDO','CANCELADO','REVOCADO')");

            migrationBuilder.CreateIndex(
                name: "IX_Validacion_ConsultadoEn",
                table: "Validacion",
                column: "ConsultadoEn");

            migrationBuilder.CreateIndex(
                name: "IX_Validacion_DocumentoId",
                table: "Validacion",
                column: "DocumentoId");

            migrationBuilder.CreateIndex(
                name: "IX_Validacion_IdentificadorHash",
                table: "Validacion",
                column: "IdentificadorHash");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Validacion");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Documento_Estado",
                table: "Documento");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Documento_Estado",
                table: "Documento",
                sql: "`Estado` IN ('VIGENTE','VENCIDO','CANCELADO')");
        }
    }
}
