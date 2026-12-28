using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Plataforma.Infrastructure.Banco.Migrations
{
    /// <inheritdoc />
    public partial class CriaRelatorios : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Relatorio",
                schema: "gestia",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EquipeId = table.Column<Guid>(type: "uuid", nullable: false),
                    GeradoPorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    PeriodoInicio = table.Column<DateOnly>(type: "date", nullable: false),
                    PeriodoFim = table.Column<DateOnly>(type: "date", nullable: false),
                    ConteudoMarkdown = table.Column<string>(type: "text", nullable: false),
                    CriadoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Numeros = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Relatorio", x => x.Id);
                    table.UniqueConstraint("AK_Relatorio_Id_EquipeId", x => new { x.Id, x.EquipeId });
                    table.CheckConstraint("CK_Relatorio_PeriodoFim", "\"PeriodoFim\" >= \"PeriodoInicio\"");
                    table.CheckConstraint("CK_Relatorio_Tipo", "\"Tipo\" IN ('Periodo')");
                    table.ForeignKey(
                        name: "FK_Relatorio_Equipe_EquipeId",
                        column: x => x.EquipeId,
                        principalSchema: "gestia",
                        principalTable: "Equipe",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Relatorio_Usuario_GeradoPorId",
                        column: x => x.GeradoPorId,
                        principalSchema: "gestia",
                        principalTable: "Usuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RelatorioFonte",
                schema: "gestia",
                columns: table => new
                {
                    RelatorioId = table.Column<Guid>(type: "uuid", nullable: false),
                    TrechoId = table.Column<Guid>(type: "uuid", nullable: false),
                    EquipeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Ordem = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RelatorioFonte", x => new { x.RelatorioId, x.TrechoId });
                    table.ForeignKey(
                        name: "FK_RelatorioFonte_Relatorio_RelatorioId_EquipeId",
                        columns: x => new { x.RelatorioId, x.EquipeId },
                        principalSchema: "gestia",
                        principalTable: "Relatorio",
                        principalColumns: new[] { "Id", "EquipeId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RelatorioFonte_TrechoDocumento_TrechoId_EquipeId",
                        columns: x => new { x.TrechoId, x.EquipeId },
                        principalSchema: "gestia",
                        principalTable: "TrechoDocumento",
                        principalColumns: new[] { "Id", "EquipeId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Relatorio_EquipeId_CriadoEm",
                schema: "gestia",
                table: "Relatorio",
                columns: new[] { "EquipeId", "CriadoEm" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_RelatorioFonte_RelatorioId_Ordem",
                schema: "gestia",
                table: "RelatorioFonte",
                columns: new[] { "RelatorioId", "Ordem" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RelatorioFonte",
                schema: "gestia");

            migrationBuilder.DropTable(
                name: "Relatorio",
                schema: "gestia");
        }
    }
}
