using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orquestrador.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddSyncStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StatusSincronizacao",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UsuarioId = table.Column<Guid>(type: "uuid", nullable: false),
                    UltimaExecucaoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UltimaSincronizacaoBemSucedidaEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UltimoStatus = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    UltimaMensagem = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    UltimasMensagensEncontradas = table.Column<int>(type: "integer", nullable: false),
                    UltimosImportados = table.Column<int>(type: "integer", nullable: false),
                    UltimosErros = table.Column<int>(type: "integer", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StatusSincronizacao", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StatusSincronizacao_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StatusSincronizacao_UsuarioId",
                table: "StatusSincronizacao",
                column: "UsuarioId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StatusSincronizacao");
        }
    }
}
