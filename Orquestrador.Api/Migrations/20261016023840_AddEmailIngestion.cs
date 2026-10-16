using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orquestrador.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddEmailIngestion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MensagensEmail",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UsuarioId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExternalId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Remetente = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    Assunto = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    RecebidaEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Tipo = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    ProcessadaEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MensagensEmail", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MensagensEmail_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MensagensEmail_UsuarioId_ExternalId",
                table: "MensagensEmail",
                columns: new[] { "UsuarioId", "ExternalId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MensagensEmail");
        }
    }
}
