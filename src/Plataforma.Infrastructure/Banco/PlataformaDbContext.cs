using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Domain.Auditoria;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Organizacoes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Infrastructure.Banco;

public sealed class PlataformaDbContext(
    DbContextOptions<PlataformaDbContext> opcoes, IContextoOrganizacao contexto)
    : DbContext(opcoes), IBanco
{
    public const string Esquema = "gestia";

    public DbSet<Organizacao> Organizacoes => Set<Organizacao>();

    public DbSet<Usuario> Usuarios => Set<Usuario>();

    public DbSet<TokenRedefinicaoSenha> TokensRedefinicaoSenha => Set<TokenRedefinicaoSenha>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<Equipe> Equipes => Set<Equipe>();

    public DbSet<MembroEquipe> MembrosEquipe => Set<MembroEquipe>();

    public DbSet<LogAuditoria> LogsAuditoria => Set<LogAuditoria>();

    // O EF lê esta propriedade a cada consulta, e não só ao montar o modelo.
    private Guid? EmpresaId => contexto.OrganizacaoId;

    protected override void ConfigureConventions(ModelConfigurationBuilder configuracao)
    {
        configuracao.Properties<Enum>().HaveConversion<string>().HaveMaxLength(20);
        // Os índices são só os declarados. A convenção criaria um por chave estrangeira.
        configuracao.Conventions.Remove<ForeignKeyIndexConvention>();
    }

    protected override void OnModelCreating(ModelBuilder modelo)
    {
        modelo.HasDefaultSchema(Esquema);
        modelo.ApplyConfigurationsFromAssembly(typeof(PlataformaDbContext).Assembly);
        FiltrarPorEmpresa(modelo);
    }

    /// <summary>
    /// Toda entidade entra aqui, inclusive as de ligação: com filtro só em um lado da relação, uma
    /// consulta perderia linhas sem avisar. A comparação com nulo é explícita porque, sem ela, a
    /// falta de empresa devolveria o SuperAdmin, que também não tem empresa.
    /// </summary>
    private void FiltrarPorEmpresa(ModelBuilder modelo)
    {
        modelo.Entity<Organizacao>().HasQueryFilter(
            Filtros.Organizacao, x => EmpresaId != null && x.Id == EmpresaId);
        modelo.Entity<Usuario>().HasQueryFilter(
            Filtros.Organizacao, x => EmpresaId != null && x.OrganizacaoId == EmpresaId);
        modelo.Entity<TokenRedefinicaoSenha>().HasQueryFilter(
            Filtros.Organizacao, x => EmpresaId != null && x.Usuario.OrganizacaoId == EmpresaId);
        modelo.Entity<RefreshToken>().HasQueryFilter(
            Filtros.Organizacao, x => EmpresaId != null && x.Usuario.OrganizacaoId == EmpresaId);
        modelo.Entity<LogAuditoria>().HasQueryFilter(
            Filtros.Organizacao, x => EmpresaId != null && x.OrganizacaoId == EmpresaId);
        modelo.Entity<Equipe>().HasQueryFilter(
            Filtros.Organizacao, x => EmpresaId != null && x.OrganizacaoId == EmpresaId);
        modelo.Entity<MembroEquipe>().HasQueryFilter(
            Filtros.Organizacao, x => EmpresaId != null && x.Equipe.OrganizacaoId == EmpresaId);
    }
}
