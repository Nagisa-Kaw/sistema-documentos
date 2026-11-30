using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaDocumentos.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddConsultaEmisionesIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_EmisionDocumento_EmitidoEn_DocumentoId",
                table: "EmisionDocumento",
                columns: new[] { "EmitidoEn", "DocumentoId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_EmisionDocumento_EmitidoEn_DocumentoId",
                table: "EmisionDocumento");
        }
    }
}
