using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Plataforma.Infrastructure.Banco.Migrations
{
    /// <inheritdoc />
    public partial class CriaEquipesEVinculos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Equipe",
                schema: "gestia",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizacaoId = table.Column<Guid>(type: "uuid", nullable: false),
                    Nome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false, collation: "pt-BR-x-icu"),
                    NomeNormalizado = table.Column<string>(type: "text", nullable: false, computedColumnSql: "lower(\"Nome\")", stored: true),
                    Descricao = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Ativa = table.Column<bool>(type: "boolean", nullable: false),
                    CriadoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Equipe", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Equipe_Organizacao_OrganizacaoId",
                        column: x => x.OrganizacaoId,
                        principalSchema: "gestia",
                        principalTable: "Organizacao",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MembroEquipe",
                schema: "gestia",
                columns: table => new
                {
                    EquipeId = table.Column<Guid>(type: "uuid", nullable: false),
                    UsuarioId = table.Column<Guid>(type: "uuid", nullable: false),
                    Papel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    EntrouEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SaiuEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembroEquipe", x => new { x.EquipeId, x.UsuarioId });
                    table.CheckConstraint("CK_MembroEquipe_Papel", "\"Papel\" IN ('Diretor', 'Colaborador')");
                    table.ForeignKey(
                        name: "FK_MembroEquipe_Equipe_EquipeId",
                        column: x => x.EquipeId,
                        principalSchema: "gestia",
                        principalTable: "Equipe",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MembroEquipe_Usuario_UsuarioId",
                        column: x => x.UsuarioId,
                        principalSchema: "gestia",
                        principalTable: "Usuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Equipe_OrganizacaoId_NomeNormalizado",
                schema: "gestia",
                table: "Equipe",
                columns: new[] { "OrganizacaoId", "NomeNormalizado" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MembroEquipe_UsuarioId",
                schema: "gestia",
                table: "MembroEquipe",
                column: "UsuarioId",
                filter: "\"SaiuEm\" IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MembroEquipe",
                schema: "gestia");

            migrationBuilder.DropTable(
                name: "Equipe",
                schema: "gestia");
        }
    }
}
