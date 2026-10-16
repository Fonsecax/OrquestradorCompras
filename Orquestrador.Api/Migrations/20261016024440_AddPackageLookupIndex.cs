using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orquestrador.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddPackageLookupIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Pacotes_UsuarioId",
                table: "Pacotes");

            migrationBuilder.CreateIndex(
                name: "IX_Pacotes_UsuarioId_CodigoRastreio",
                table: "Pacotes",
                columns: new[] { "UsuarioId", "CodigoRastreio" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Pacotes_UsuarioId_CodigoRastreio",
                table: "Pacotes");

            migrationBuilder.CreateIndex(
                name: "IX_Pacotes_UsuarioId",
                table: "Pacotes",
                column: "UsuarioId");
        }
    }
}
