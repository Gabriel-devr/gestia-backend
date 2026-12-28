using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Plataforma.Infrastructure.Banco.Migrations
{
    /// <inheritdoc />
    public partial class CriaDecisoesEAcoes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_TrechoDocumento_Id_DocumentoId_EquipeId",
                schema: "gestia",
                table: "TrechoDocumento",
                columns: new[] { "Id", "DocumentoId", "EquipeId" });

            migrationBuilder.CreateTable(
                name: "Decisao",
                schema: "gestia",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EquipeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Titulo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Contexto = table.Column<string>(type: "text", nullable: false),
                    Alternativas = table.Column<string>(type: "text", nullable: false),
                    Justificativa = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    PropostaPorId = table.Column<Guid>(type: "uuid", nullable: false),
                    AvaliadaPorId = table.Column<Guid>(type: "uuid", nullable: true),
                    AvaliadaEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ComentarioAvaliacao = table.Column<string>(type: "text", nullable: true),
                    ConsultaOrigemId = table.Column<Guid>(type: "uuid", nullable: true),
                    CriadoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Decisao", x => x.Id);
                    table.UniqueConstraint("AK_Decisao_Id_EquipeId", x => new { x.Id, x.EquipeId });
                    table.CheckConstraint("CK_Decisao_AvaliadaEm", "(\"Status\" IN ('Aprovada', 'Rejeitada', 'EmRevisao')) = (\"AvaliadaEm\" IS NOT NULL)");
                    table.CheckConstraint("CK_Decisao_AvaliadaPorId", "(\"Status\" IN ('Aprovada', 'Rejeitada', 'EmRevisao')) = (\"AvaliadaPorId\" IS NOT NULL)");
                    table.CheckConstraint("CK_Decisao_ComentarioAvaliacao", "\"Status\" <> 'Rejeitada' OR \"ComentarioAvaliacao\" IS NOT NULL");
                    table.CheckConstraint("CK_Decisao_PropostaPorId", "\"AvaliadaPorId\" <> \"PropostaPorId\"");
                    table.CheckConstraint("CK_Decisao_Status", "\"Status\" IN ('Rascunho', 'AguardandoAprovacao', 'Aprovada', 'Rejeitada', 'EmRevisao')");
                    table.ForeignKey(
                        name: "FK_Decisao_Consulta_ConsultaOrigemId_EquipeId",
                        columns: x => new { x.ConsultaOrigemId, x.EquipeId },
                        principalSchema: "gestia",
                        principalTable: "Consulta",
                        principalColumns: new[] { "Id", "EquipeId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Decisao_Equipe_EquipeId",
                        column: x => x.EquipeId,
                        principalSchema: "gestia",
                        principalTable: "Equipe",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Decisao_Usuario_AvaliadaPorId",
                        column: x => x.AvaliadaPorId,
                        principalSchema: "gestia",
                        principalTable: "Usuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Decisao_Usuario_PropostaPorId",
                        column: x => x.PropostaPorId,
                        principalSchema: "gestia",
                        principalTable: "Usuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Acao",
                schema: "gestia",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EquipeId = table.Column<Guid>(type: "uuid", nullable: false),
                    DecisaoId = table.Column<Guid>(type: "uuid", nullable: true),
                    Titulo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Descricao = table.Column<string>(type: "text", nullable: false),
                    ResponsavelId = table.Column<Guid>(type: "uuid", nullable: false),
                    CriadaPorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Prazo = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ConcluidaEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CriadoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Acao", x => x.Id);
                    table.CheckConstraint("CK_Acao_ConcluidaEm", "(\"Status\" = 'Concluida') = (\"ConcluidaEm\" IS NOT NULL)");
                    table.CheckConstraint("CK_Acao_Status", "\"Status\" IN ('Aberta', 'EmAndamento', 'Concluida', 'Cancelada')");
                    table.ForeignKey(
                        name: "FK_Acao_Decisao_DecisaoId_EquipeId",
                        columns: x => new { x.DecisaoId, x.EquipeId },
                        principalSchema: "gestia",
                        principalTable: "Decisao",
                        principalColumns: new[] { "Id", "EquipeId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Acao_Equipe_EquipeId",
                        column: x => x.EquipeId,
                        principalSchema: "gestia",
                        principalTable: "Equipe",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Acao_Usuario_CriadaPorId",
                        column: x => x.CriadaPorId,
                        principalSchema: "gestia",
                        principalTable: "Usuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Acao_Usuario_ResponsavelId",
                        column: x => x.ResponsavelId,
                        principalSchema: "gestia",
                        principalTable: "Usuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FonteDecisao",
                schema: "gestia",
                columns: table => new
                {
                    DecisaoId = table.Column<Guid>(type: "uuid", nullable: false),
                    TrechoId = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentoId = table.Column<Guid>(type: "uuid", nullable: false),
                    EquipeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Ordem = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FonteDecisao", x => new { x.DecisaoId, x.TrechoId });
                    table.ForeignKey(
                        name: "FK_FonteDecisao_Decisao_DecisaoId_EquipeId",
                        columns: x => new { x.DecisaoId, x.EquipeId },
                        principalSchema: "gestia",
                        principalTable: "Decisao",
                        principalColumns: new[] { "Id", "EquipeId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FonteDecisao_TrechoDocumento_TrechoId_DocumentoId_EquipeId",
                        columns: x => new { x.TrechoId, x.DocumentoId, x.EquipeId },
                        principalSchema: "gestia",
                        principalTable: "TrechoDocumento",
                        principalColumns: new[] { "Id", "DocumentoId", "EquipeId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Acao_EquipeId_Prazo",
                schema: "gestia",
                table: "Acao",
                columns: new[] { "EquipeId", "Prazo" });

            migrationBuilder.CreateIndex(
                name: "IX_Acao_ResponsavelId_Prazo",
                schema: "gestia",
                table: "Acao",
                columns: new[] { "ResponsavelId", "Prazo" });

            migrationBuilder.CreateIndex(
                name: "IX_Decisao_EquipeId_CriadoEm",
                schema: "gestia",
                table: "Decisao",
                columns: new[] { "EquipeId", "CriadoEm" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_Decisao_EquipeId_Status",
                schema: "gestia",
                table: "Decisao",
                columns: new[] { "EquipeId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_FonteDecisao_DecisaoId_Ordem",
                schema: "gestia",
                table: "FonteDecisao",
                columns: new[] { "DecisaoId", "Ordem" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FonteDecisao_DocumentoId",
                schema: "gestia",
                table: "FonteDecisao",
                column: "DocumentoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Acao",
                schema: "gestia");

            migrationBuilder.DropTable(
                name: "FonteDecisao",
                schema: "gestia");

            migrationBuilder.DropTable(
                name: "Decisao",
                schema: "gestia");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_TrechoDocumento_Id_DocumentoId_EquipeId",
                schema: "gestia",
                table: "TrechoDocumento");
        }
    }
}
