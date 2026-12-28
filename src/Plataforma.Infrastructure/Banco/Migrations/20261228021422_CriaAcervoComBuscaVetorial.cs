using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Pgvector;

#nullable disable

namespace Plataforma.Infrastructure.Banco.Migrations
{
    /// <inheritdoc />
    public partial class CriaAcervoComBuscaVetorial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:extensions.vector", ",,");

            migrationBuilder.CreateTable(
                name: "Documento",
                schema: "gestia",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EquipeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Titulo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    SubstituiDocumentoId = table.Column<Guid>(type: "uuid", nullable: true),
                    NomeArquivo = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    CaminhoStorage = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    MimeType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    TamanhoBytes = table.Column<int>(type: "integer", nullable: false),
                    HashSha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    TotalPaginas = table.Column<int>(type: "integer", nullable: true),
                    StatusIndexacao = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ErroIndexacao = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    IndexarAPartirDe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    TentativasIndexacao = table.Column<short>(type: "smallint", nullable: false),
                    IndexadoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    EnviadoPorId = table.Column<Guid>(type: "uuid", nullable: false),
                    CriadoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Documento", x => x.Id);
                    table.UniqueConstraint("AK_Documento_Id_EquipeId", x => new { x.Id, x.EquipeId });
                    table.CheckConstraint("CK_Documento_ErroIndexacao", "(\"StatusIndexacao\" = 'Erro') = (\"ErroIndexacao\" IS NOT NULL)");
                    table.CheckConstraint("CK_Documento_IndexadoEm", "(\"StatusIndexacao\" = 'Indexado') = (\"IndexadoEm\" IS NOT NULL)");
                    table.CheckConstraint("CK_Documento_IndexarAPartirDe", "(\"StatusIndexacao\" IN ('Pendente', 'Processando')) = (\"IndexarAPartirDe\" IS NOT NULL)");
                    table.CheckConstraint("CK_Documento_Status", "\"Status\" IN ('Vigente', 'Substituido', 'Revogado')");
                    table.CheckConstraint("CK_Documento_StatusIndexacao", "\"StatusIndexacao\" IN ('Pendente', 'Processando', 'Indexado', 'Erro')");
                    table.CheckConstraint("CK_Documento_TamanhoBytes", "\"TamanhoBytes\" BETWEEN 1 AND 20971520");
                    table.CheckConstraint("CK_Documento_Tipo", "\"Tipo\" IN ('Norma', 'Procedimento', 'Manual', 'Ata', 'Planilha', 'Outro')");
                    table.CheckConstraint("CK_Documento_TotalPaginas", "\"StatusIndexacao\" <> 'Indexado' OR (\"TotalPaginas\" IS NOT NULL AND \"TotalPaginas\" >= 1)");
                    table.ForeignKey(
                        name: "FK_Documento_Documento_SubstituiDocumentoId_EquipeId",
                        columns: x => new { x.SubstituiDocumentoId, x.EquipeId },
                        principalSchema: "gestia",
                        principalTable: "Documento",
                        principalColumns: new[] { "Id", "EquipeId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Documento_Equipe_EquipeId",
                        column: x => x.EquipeId,
                        principalSchema: "gestia",
                        principalTable: "Equipe",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Documento_Usuario_EnviadoPorId",
                        column: x => x.EnviadoPorId,
                        principalSchema: "gestia",
                        principalTable: "Usuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BlocoBusca",
                schema: "gestia",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentoId = table.Column<Guid>(type: "uuid", nullable: false),
                    EquipeId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrdemInicial = table.Column<int>(type: "integer", nullable: false),
                    OrdemFinal = table.Column<int>(type: "integer", nullable: false),
                    Conteudo = table.Column<string>(type: "text", nullable: false),
                    Embedding = table.Column<Vector>(type: "extensions.vector(768)", nullable: false),
                    Tokens = table.Column<int>(type: "integer", nullable: false),
                    CriadoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BlocoBusca", x => x.Id);
                    table.CheckConstraint("CK_BlocoBusca_OrdemFinal", "\"OrdemFinal\" >= \"OrdemInicial\"");
                    table.ForeignKey(
                        name: "FK_BlocoBusca_Documento_DocumentoId_EquipeId",
                        columns: x => new { x.DocumentoId, x.EquipeId },
                        principalSchema: "gestia",
                        principalTable: "Documento",
                        principalColumns: new[] { "Id", "EquipeId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PerguntaSugerida",
                schema: "gestia",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentoId = table.Column<Guid>(type: "uuid", nullable: false),
                    EquipeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Pergunta = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    CriadoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PerguntaSugerida", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PerguntaSugerida_Documento_DocumentoId_EquipeId",
                        columns: x => new { x.DocumentoId, x.EquipeId },
                        principalSchema: "gestia",
                        principalTable: "Documento",
                        principalColumns: new[] { "Id", "EquipeId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TrechoDocumento",
                schema: "gestia",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentoId = table.Column<Guid>(type: "uuid", nullable: false),
                    EquipeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Ordem = table.Column<int>(type: "integer", nullable: false),
                    Pagina = table.Column<int>(type: "integer", nullable: false),
                    Secao = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Conteudo = table.Column<string>(type: "text", nullable: false),
                    EhTitulo = table.Column<bool>(type: "boolean", nullable: false),
                    CriadoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrechoDocumento", x => x.Id);
                    table.CheckConstraint("CK_TrechoDocumento_Pagina", "\"Pagina\" >= 1");
                    table.ForeignKey(
                        name: "FK_TrechoDocumento_Documento_DocumentoId_EquipeId",
                        columns: x => new { x.DocumentoId, x.EquipeId },
                        principalSchema: "gestia",
                        principalTable: "Documento",
                        principalColumns: new[] { "Id", "EquipeId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BlocoBusca_DocumentoId_OrdemInicial",
                schema: "gestia",
                table: "BlocoBusca",
                columns: new[] { "DocumentoId", "OrdemInicial" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BlocoBusca_EquipeId",
                schema: "gestia",
                table: "BlocoBusca",
                column: "EquipeId");

            migrationBuilder.CreateIndex(
                name: "IX_Documento_EquipeId_CriadoEm",
                schema: "gestia",
                table: "Documento",
                columns: new[] { "EquipeId", "CriadoEm" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_Documento_EquipeId_HashSha256",
                schema: "gestia",
                table: "Documento",
                columns: new[] { "EquipeId", "HashSha256" },
                unique: true,
                filter: "\"Status\" <> 'Substituido' AND \"StatusIndexacao\" <> 'Erro'");

            migrationBuilder.CreateIndex(
                name: "IX_Documento_IndexarAPartirDe",
                schema: "gestia",
                table: "Documento",
                column: "IndexarAPartirDe",
                filter: "\"StatusIndexacao\" IN ('Pendente', 'Processando')");

            migrationBuilder.CreateIndex(
                name: "IX_Documento_SubstituiDocumentoId",
                schema: "gestia",
                table: "Documento",
                column: "SubstituiDocumentoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PerguntaSugerida_EquipeId",
                schema: "gestia",
                table: "PerguntaSugerida",
                column: "EquipeId");

            migrationBuilder.CreateIndex(
                name: "IX_TrechoDocumento_DocumentoId_Ordem",
                schema: "gestia",
                table: "TrechoDocumento",
                columns: new[] { "DocumentoId", "Ordem" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BlocoBusca",
                schema: "gestia");

            migrationBuilder.DropTable(
                name: "PerguntaSugerida",
                schema: "gestia");

            migrationBuilder.DropTable(
                name: "TrechoDocumento",
                schema: "gestia");

            migrationBuilder.DropTable(
                name: "Documento",
                schema: "gestia");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:extensions.vector", ",,");
        }
    }
}
