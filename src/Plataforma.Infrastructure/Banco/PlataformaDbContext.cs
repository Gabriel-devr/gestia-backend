using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Npgsql;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Domain.Auditoria;
using Plataforma.Domain.Documentos;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Organizacoes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Infrastructure.Banco;

public sealed class PlataformaDbContext(
    DbContextOptions<PlataformaDbContext> opcoes, IContextoOrganizacao contexto)
    : DbContext(opcoes), IBanco
{
    public const string Esquema = "gestia";
    public const string EsquemaDeExtensoes = "extensions";

    public DbSet<Organizacao> Organizacoes => Set<Organizacao>();

    public DbSet<Usuario> Usuarios => Set<Usuario>();

    public DbSet<TokenRedefinicaoSenha> TokensRedefinicaoSenha => Set<TokenRedefinicaoSenha>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<Equipe> Equipes => Set<Equipe>();

    public DbSet<MembroEquipe> MembrosEquipe => Set<MembroEquipe>();

    public DbSet<Documento> Documentos => Set<Documento>();

    public DbSet<TrechoDocumento> TrechosDocumento => Set<TrechoDocumento>();

    public DbSet<BlocoBusca> BlocosBusca => Set<BlocoBusca>();

    public DbSet<PerguntaSugerida> PerguntasSugeridas => Set<PerguntaSugerida>();

    public DbSet<LogAuditoria> LogsAuditoria => Set<LogAuditoria>();

    // O EF lê esta propriedade a cada consulta, e não só ao montar o modelo.
    private Guid? EmpresaId => contexto.OrganizacaoId;

    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateException erro)
            when (erro.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
            } recusa)
        {
            throw new RegistroRepetidoException(recusa.ConstraintName, recusa);
        }
    }

    public Task TravarUsuarioAsync(
        Guid usuarioId, TravaDeUsuario trava, CancellationToken cancelamento)
    {
        ExigirTransacao();
        return trava == TravaDeUsuario.Exclusiva
            ? Database.ExecuteSqlAsync(
                $"""SELECT 1 FROM gestia."Usuario" WHERE "Id" = {usuarioId} FOR NO KEY UPDATE""",
                cancelamento)
            : Database.ExecuteSqlAsync(
                $"""SELECT 1 FROM gestia."Usuario" WHERE "Id" = {usuarioId} FOR SHARE""",
                cancelamento);
    }

    public Task TravarEquipeAsync(Guid equipeId, CancellationToken cancelamento)
    {
        ExigirTransacao();
        return Database.ExecuteSqlAsync(
            $"""SELECT 1 FROM gestia."Equipe" WHERE "Id" = {equipeId} FOR NO KEY UPDATE""",
            cancelamento);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configuracao)
    {
        configuracao.Properties<Enum>().HaveConversion<string>().HaveMaxLength(20);
        // Os índices são só os declarados. A convenção criaria um por chave estrangeira.
        configuracao.Conventions.Remove<ForeignKeyIndexConvention>();
    }

    protected override void OnModelCreating(ModelBuilder modelo)
    {
        modelo.HasDefaultSchema(Esquema);
        modelo.HasPostgresExtension(EsquemaDeExtensoes, "vector");
        modelo.ApplyConfigurationsFromAssembly(typeof(PlataformaDbContext).Assembly);
        FiltrarPorEmpresa(modelo);
    }

    private void ExigirTransacao()
    {
        if (Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Fora de uma transação, a trava não dura nada.");
        }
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
        modelo.Entity<Documento>().HasQueryFilter(
            Filtros.Organizacao, x => EmpresaId != null && x.Equipe.OrganizacaoId == EmpresaId);
        modelo.Entity<TrechoDocumento>().HasQueryFilter(
            Filtros.Organizacao,
            x => EmpresaId != null && x.Documento.Equipe.OrganizacaoId == EmpresaId);
        modelo.Entity<BlocoBusca>().HasQueryFilter(
            Filtros.Organizacao,
            x => EmpresaId != null && x.Documento.Equipe.OrganizacaoId == EmpresaId);
        modelo.Entity<PerguntaSugerida>().HasQueryFilter(
            Filtros.Organizacao,
            x => EmpresaId != null && x.Documento.Equipe.OrganizacaoId == EmpresaId);
    }
}
