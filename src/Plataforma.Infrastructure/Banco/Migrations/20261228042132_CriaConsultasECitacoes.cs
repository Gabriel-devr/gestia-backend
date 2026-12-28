using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Plataforma.Infrastructure.Banco.Migrations
{
    /// <inheritdoc />
    public partial class CriaConsultasECitacoes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_TrechoDocumento_Id_EquipeId",
                schema: "gestia",
                table: "TrechoDocumento",
                columns: new[] { "Id", "EquipeId" });

            migrationBuilder.CreateTable(
                name: "Consulta",
                schema: "gestia",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EquipeId = table.Column<Guid>(type: "uuid", nullable: false),
                    UsuarioId = table.Column<Guid>(type: "uuid", nullable: false),
                    Pergunta = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    Resposta = table.Column<string>(type: "text", nullable: false),
                    EncontrouEvidencia = table.Column<bool>(type: "boolean", nullable: false),
                    CriadoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Consulta", x => x.Id);
                    table.UniqueConstraint("AK_Consulta_Id_EquipeId", x => new { x.Id, x.EquipeId });
                    table.ForeignKey(
                        name: "FK_Consulta_Equipe_EquipeId",
                        column: x => x.EquipeId,
                        principalSchema: "gestia",
                        principalTable: "Equipe",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Consulta_Usuario_UsuarioId",
                        column: x => x.UsuarioId,
                        principalSchema: "gestia",
                        principalTable: "Usuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CitacaoConsulta",
                schema: "gestia",
                columns: table => new
                {
                    ConsultaId = table.Column<Guid>(type: "uuid", nullable: false),
                    TrechoId = table.Column<Guid>(type: "uuid", nullable: false),
                    EquipeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Ordem = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CitacaoConsulta", x => new { x.ConsultaId, x.TrechoId });
                    table.ForeignKey(
                        name: "FK_CitacaoConsulta_Consulta_ConsultaId_EquipeId",
                        columns: x => new { x.ConsultaId, x.EquipeId },
                        principalSchema: "gestia",
                        principalTable: "Consulta",
                        principalColumns: new[] { "Id", "EquipeId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CitacaoConsulta_TrechoDocumento_TrechoId_EquipeId",
                        columns: x => new { x.TrechoId, x.EquipeId },
                        principalSchema: "gestia",
                        principalTable: "TrechoDocumento",
                        principalColumns: new[] { "Id", "EquipeId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CitacaoConsulta_ConsultaId_Ordem",
                schema: "gestia",
                table: "CitacaoConsulta",
                columns: new[] { "ConsultaId", "Ordem" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Consulta_EquipeId_CriadoEm",
                schema: "gestia",
                table: "Consulta",
                columns: new[] { "EquipeId", "CriadoEm" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_Consulta_UsuarioId_EquipeId_CriadoEm",
                schema: "gestia",
                table: "Consulta",
                columns: new[] { "UsuarioId", "EquipeId", "CriadoEm" },
                descending: new[] { false, false, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CitacaoConsulta",
                schema: "gestia");

            migrationBuilder.DropTable(
                name: "Consulta",
                schema: "gestia");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_TrechoDocumento_Id_EquipeId",
                schema: "gestia",
                table: "TrechoDocumento");
        }
    }
}
