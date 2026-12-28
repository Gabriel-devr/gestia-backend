using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Organizacoes;
using Plataforma.Domain.Usuarios;
using Plataforma.Infrastructure.Banco;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Banco;

public sealed class FiltroPorEmpresaTests(BancoDeTeste banco)
    : IClassFixture<BancoDeTeste>, IAsyncLifetime
{
    private readonly Organizacao _uma = Exemplos.Empresa();
    private readonly Organizacao _outra = Exemplos.Empresa();

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        var super = Exemplos.SuperAdmin();
        await banco.GravarAsync(
            [.. DaEmpresa(_uma), .. DaEmpresa(_outra), super, .. TokensDe(super)]);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Sem_empresa_nada_e_lido_nem_o_SuperAdmin()
    {
        await using var escopo = banco.Abrir();

        Assert.All(await ContarAsync(escopo.Banco), c => Assert.Equal((c.Entidade, 0), c));
        // As linhas existem: quem as esconde é o filtro.
        Assert.All(
            await ContarAsync(escopo.Banco, semFiltro: true),
            c => Assert.True(c.Linhas >= 2, c.Entidade));
    }

    [Fact]
    public async Task Com_empresa_so_as_linhas_dela_sao_lidas()
    {
        await using var escopo = banco.Abrir(_uma.Id);
        var lido = escopo.Banco;

        Assert.Equal(_uma.Id, (await lido.Organizacoes.SingleAsync(Cancelamento)).Id);
        Assert.Equal(_uma.Id, (await lido.Usuarios.SingleAsync(Cancelamento)).OrganizacaoId);
        Assert.Equal(_uma.Id, (await lido.Equipes.SingleAsync(Cancelamento)).OrganizacaoId);
        Assert.Equal(
            _uma.Id,
            await lido.MembrosEquipe.Select(m => m.Equipe.OrganizacaoId).SingleAsync(Cancelamento));
        Assert.Equal(
            _uma.Id,
            await lido.RefreshTokens.Select(t => t.Usuario.OrganizacaoId).SingleAsync(Cancelamento));
        Assert.Equal(
            _uma.Id,
            await lido.TokensRedefinicaoSenha
                .Select(t => t.Usuario.OrganizacaoId).SingleAsync(Cancelamento));
        Assert.All(
            await lido.LogsAuditoria.ToListAsync(Cancelamento),
            l => Assert.Equal(_uma.Id, l.OrganizacaoId));
    }

    [Fact]
    public async Task Toda_entidade_tem_o_filtro()
    {
        await using var escopo = banco.Abrir();

        Assert.All(
            escopo.Banco.Model.GetEntityTypes().Where(e => !e.IsOwned()),
            e => Assert.True(
                e.GetDeclaredQueryFilters().Any(f => f.Key == Filtros.Organizacao),
                $"{e.ClrType.Name} está sem o filtro por empresa."));
    }

    private static object[] DaEmpresa(Organizacao empresa)
    {
        var (equipe, pessoa) = (Exemplos.Equipe(empresa), Exemplos.Pessoa(empresa));
        return
        [
            empresa, equipe, pessoa,
            new MembroEquipe(equipe.Id, pessoa.Id, PapelEquipe.Diretor, Exemplos.Agora),
            .. TokensDe(pessoa),
        ];
    }

    private static object[] TokensDe(Usuario pessoa) =>
    [
        new TokenRedefinicaoSenha(pessoa.Id, Exemplos.HashNovo(), Exemplos.Agora),
        new RefreshToken(
            pessoa.Id, Guid.NewGuid(), Exemplos.HashNovo(), Exemplos.Agora,
            Exemplos.Agora.AddDays(7)),
    ];

    private static async Task<List<(string Entidade, int Linhas)>> ContarAsync(
        PlataformaDbContext banco, bool semFiltro = false)
    {
        return
        [
            await Contar(banco.Organizacoes),
            await Contar(banco.Usuarios),
            await Contar(banco.TokensRedefinicaoSenha),
            await Contar(banco.RefreshTokens),
            await Contar(banco.Equipes),
            await Contar(banco.MembrosEquipe),
            await Contar(banco.LogsAuditoria),
        ];

        async Task<(string, int)> Contar<T>(IQueryable<T> linhas) where T : class => (
            typeof(T).Name,
            await (semFiltro ? linhas.IgnoreQueryFilters([Filtros.Organizacao]) : linhas)
                .CountAsync(Cancelamento));
    }
}
