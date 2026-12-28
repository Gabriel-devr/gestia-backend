using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Plataforma.Infrastructure.Banco.Migrations
{
    /// <inheritdoc />
    public partial class CriaOrganizacoesEUsuarios : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "gestia");

            migrationBuilder.CreateTable(
                name: "Organizacao",
                schema: "gestia",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Nome = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "pt-BR-x-icu"),
                    Cnpj = table.Column<string>(type: "character varying(14)", maxLength: 14, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CriadoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Organizacao", x => x.Id);
                    table.CheckConstraint("CK_Organizacao_Cnpj", "\"Cnpj\" ~ '^[A-Z0-9]{12}[0-9]{2}$'");
                    table.CheckConstraint("CK_Organizacao_Status", "\"Status\" IN ('Ativa', 'Suspensa')");
                });

            migrationBuilder.CreateTable(
                name: "Usuario",
                schema: "gestia",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizacaoId = table.Column<Guid>(type: "uuid", nullable: true),
                    Nome = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "pt-BR-x-icu"),
                    Email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false, collation: "pt-BR-x-icu"),
                    EmailNormalizado = table.Column<string>(type: "text", nullable: false, computedColumnSql: "lower(\"Email\")", stored: true),
                    SenhaHash = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    PapelSistema = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Ativo = table.Column<bool>(type: "boolean", nullable: false),
                    CriadoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Usuario", x => x.Id);
                    table.CheckConstraint("CK_Usuario_OrganizacaoId", "(\"PapelSistema\" = 'SuperAdmin') = (\"OrganizacaoId\" IS NULL)");
                    table.CheckConstraint("CK_Usuario_PapelSistema", "\"PapelSistema\" IN ('SuperAdmin', 'Admin', 'Usuario')");
                    table.ForeignKey(
                        name: "FK_Usuario_Organizacao_OrganizacaoId",
                        column: x => x.OrganizacaoId,
                        principalSchema: "gestia",
                        principalTable: "Organizacao",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LogAuditoria",
                schema: "gestia",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizacaoId = table.Column<Guid>(type: "uuid", nullable: true),
                    UsuarioId = table.Column<Guid>(type: "uuid", nullable: true),
                    Acao = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Entidade = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    EntidadeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Dados = table.Column<string>(type: "jsonb", nullable: false),
                    CriadoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LogAuditoria", x => x.Id);
                    table.CheckConstraint("CK_LogAuditoria_Acao", "\"Acao\" IN ('Criou', 'Alterou')");
                    table.ForeignKey(
                        name: "FK_LogAuditoria_Organizacao_OrganizacaoId",
                        column: x => x.OrganizacaoId,
                        principalSchema: "gestia",
                        principalTable: "Organizacao",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LogAuditoria_Usuario_UsuarioId",
                        column: x => x.UsuarioId,
                        principalSchema: "gestia",
                        principalTable: "Usuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RefreshToken",
                schema: "gestia",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UsuarioId = table.Column<Guid>(type: "uuid", nullable: false),
                    FamiliaId = table.Column<Guid>(type: "uuid", nullable: false),
                    TokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ExpiraEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UsadoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RevogadoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CriadoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RefreshToken", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RefreshToken_Usuario_UsuarioId",
                        column: x => x.UsuarioId,
                        principalSchema: "gestia",
                        principalTable: "Usuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TokenRedefinicaoSenha",
                schema: "gestia",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UsuarioId = table.Column<Guid>(type: "uuid", nullable: false),
                    TokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ExpiraEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UsadoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CriadoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TokenRedefinicaoSenha", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TokenRedefinicaoSenha_Usuario_UsuarioId",
                        column: x => x.UsuarioId,
                        principalSchema: "gestia",
                        principalTable: "Usuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LogAuditoria_Entidade_EntidadeId",
                schema: "gestia",
                table: "LogAuditoria",
                columns: new[] { "Entidade", "EntidadeId" });

            migrationBuilder.CreateIndex(
                name: "IX_LogAuditoria_OrganizacaoId_CriadoEm",
                schema: "gestia",
                table: "LogAuditoria",
                columns: new[] { "OrganizacaoId", "CriadoEm" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_Organizacao_Cnpj",
                schema: "gestia",
                table: "Organizacao",
                column: "Cnpj",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RefreshToken_FamiliaId",
                schema: "gestia",
                table: "RefreshToken",
                column: "FamiliaId");

            migrationBuilder.CreateIndex(
                name: "IX_RefreshToken_TokenHash",
                schema: "gestia",
                table: "RefreshToken",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RefreshToken_UsuarioId",
                schema: "gestia",
                table: "RefreshToken",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_TokenRedefinicaoSenha_TokenHash",
                schema: "gestia",
                table: "TokenRedefinicaoSenha",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TokenRedefinicaoSenha_UsuarioId",
                schema: "gestia",
                table: "TokenRedefinicaoSenha",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_Usuario_EmailNormalizado",
                schema: "gestia",
                table: "Usuario",
                column: "EmailNormalizado",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Usuario_OrganizacaoId_Nome",
                schema: "gestia",
                table: "Usuario",
                columns: new[] { "OrganizacaoId", "Nome" });

            // As permissões padrão de infra/papeis.sql dão leitura e escrita em toda tabela nova. Sem o
            // script, o papel não existe e a migration para aqui, em vez de deixar o log alterável.
            migrationBuilder.Sql(
                "REVOKE UPDATE, DELETE ON gestia.\"LogAuditoria\" FROM gestia_app;");
            migrationBuilder.Sql(
                "REVOKE ALL ON gestia.\"__EFMigrationsHistory\" FROM gestia_app;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LogAuditoria",
                schema: "gestia");

            migrationBuilder.DropTable(
                name: "RefreshToken",
                schema: "gestia");

            migrationBuilder.DropTable(
                name: "TokenRedefinicaoSenha",
                schema: "gestia");

            migrationBuilder.DropTable(
                name: "Usuario",
                schema: "gestia");

            migrationBuilder.DropTable(
                name: "Organizacao",
                schema: "gestia");
        }
    }
}
