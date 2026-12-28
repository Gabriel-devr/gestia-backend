using Microsoft.EntityFrameworkCore;
using Npgsql;
using Plataforma.Application.Acesso;
using Plataforma.Application.Banco;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;
using Plataforma.Infrastructure.Banco;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Banco;

/// <summary>Dois pedidos ao mesmo tempo, cada um com a sua conexão.</summary>
public sealed class ConcorrenciaTests(BancoDeTeste banco) : IClassFixture<BancoDeTeste>
{
    private static readonly DateTimeOffset Agora = Exemplos.Agora;

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Token_de_senha_vale_para_um_pedido_so()
    {
        var hash = Exemplos.HashNovo();
        await GravarPessoaAsync(id => new TokenRedefinicaoSenha(id, hash, Agora));

        await SoOPrimeiroUsaAsync(b => b.TokensRedefinicaoSenha
            .IgnoreQueryFilters([Filtros.Organizacao])
            .UsarAsync(hash, Agora, Cancelamento));
    }

    [Fact]
    public async Task Refresh_token_e_trocado_uma_vez_so()
    {
        var hash = Exemplos.HashNovo();
        await GravarPessoaAsync(
            id => new RefreshToken(id, Guid.NewGuid(), hash, Agora, Agora.AddDays(7)));

        await SoOPrimeiroUsaAsync(b => b.RefreshTokens
            .IgnoreQueryFilters([Filtros.Organizacao])
            .UsarAsync(hash, Agora, Cancelamento));
    }

    [Fact]
    public async Task Token_vencido_ou_revogado_nao_e_usado()
    {
        var (senha, vencido, revogado) =
            (Exemplos.HashNovo(), Exemplos.HashNovo(), Exemplos.HashNovo());
        var prazo = Agora + TokenRedefinicaoSenha.Validade;
        await GravarPessoaAsync(
            id => new TokenRedefinicaoSenha(id, senha, Agora),
            id => new RefreshToken(id, Guid.NewGuid(), vencido, Agora, prazo),
            id => new RefreshToken(id, Guid.NewGuid(), revogado, Agora, Agora.AddDays(7)));
        await using var escopo = banco.Abrir();
        var senhas = escopo.Banco.TokensRedefinicaoSenha.IgnoreQueryFilters([Filtros.Organizacao]);
        var sessoes = escopo.Banco.RefreshTokens.IgnoreQueryFilters([Filtros.Organizacao]);
        await sessoes.Where(t => t.TokenHash == revogado)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevogadoEm, Agora), Cancelamento);

        Assert.False(await senhas.UsarAsync(senha, prazo, Cancelamento));
        Assert.False(await sessoes.UsarAsync(vencido, prazo, Cancelamento));
        Assert.False(await sessoes.UsarAsync(revogado, Agora, Cancelamento));
    }

    [Fact]
    public async Task Refresh_token_trocado_vale_por_mais_30_segundos()
    {
        var hash = Exemplos.HashNovo();
        await GravarPessoaAsync(
            id => new RefreshToken(id, Guid.NewGuid(), hash, Agora, Agora.AddDays(7)));
        await using var escopo = banco.Abrir();
        var sessoes = escopo.Banco.RefreshTokens
            .IgnoreQueryFilters([Filtros.Organizacao]).AsNoTracking()
            .Where(t => t.TokenHash == hash);

        var aberto = await sessoes.SingleAsync(Cancelamento);
        await sessoes.UsarAsync(hash, Agora, Cancelamento);
        var trocado = await sessoes.SingleAsync(Cancelamento);
        await sessoes.ExecuteUpdateAsync(
            s => s.SetProperty(t => t.RevogadoEm, Agora), Cancelamento);
        var revogado = await sessoes.SingleAsync(Cancelamento);

        Assert.Equal(SituacaoRefreshToken.Aberto, aberto.SituacaoEm(Agora));
        Assert.Equal(SituacaoRefreshToken.Encerrado, aberto.SituacaoEm(Agora.AddDays(7)));
        Assert.Equal(SituacaoRefreshToken.TrocadoAgora, trocado.SituacaoEm(Agora.AddSeconds(30)));
        Assert.Equal(SituacaoRefreshToken.Reusado, trocado.SituacaoEm(Agora.AddSeconds(31)));
        Assert.Equal(SituacaoRefreshToken.Encerrado, revogado.SituacaoEm(Agora));
    }

    [Fact]
    public async Task Vinculo_e_encerrado_uma_vez_e_reaberto_uma_vez()
    {
        var (empresa, equipe, pessoa) = await GravarEquipeAsync();
        await banco.GravarComEmpresaAsync(
            empresa, new MembroEquipe(equipe, pessoa, PapelEquipe.Colaborador, Agora));

        await SoOPrimeiroGravaAsync(empresa, m => m.Encerrar(Agora.AddDays(1)));
        await SoOPrimeiroGravaAsync(
            empresa, m => m.Reabrir(PapelEquipe.Diretor, Agora.AddDays(2)));

        await using var escopo = banco.Abrir(empresa);
        var vinculo = await escopo.Banco.MembrosEquipe.SingleAsync(Cancelamento);
        Assert.Equal(PapelEquipe.Diretor, vinculo.Papel);
        Assert.Equal(Agora.AddDays(2), vinculo.EntrouEm);
        Assert.Null(vinculo.SaiuEm);
    }

    [Fact]
    public async Task Adicionar_a_mesma_pessoa_ao_mesmo_tempo_cria_um_vinculo_so()
    {
        var (empresa, equipe, pessoa) = await GravarEquipeAsync();
        await using var primeiro = banco.Abrir(empresa);
        await using var segundo = banco.Abrir(empresa);
        var processo = await segundo.FixarConexaoAsync();
        await using var transacao = await primeiro.Banco.Database.BeginTransactionAsync(Cancelamento);
        primeiro.Banco.Add(new MembroEquipe(equipe, pessoa, PapelEquipe.Diretor, Agora));
        segundo.Banco.Add(new MembroEquipe(equipe, pessoa, PapelEquipe.Colaborador, Agora));

        await primeiro.Banco.SaveChangesAsync(Cancelamento);
        var espera = segundo.Banco.SaveChangesAsync(Cancelamento);
        await banco.EsperarBloqueioAsync(processo);
        await transacao.CommitAsync(Cancelamento);

        await ErrosDoBanco.ConferirRecusaAsync(
            () => espera, PostgresErrorCodes.UniqueViolation, "PK_MembroEquipe");
    }

    private async Task SoOPrimeiroUsaAsync(Func<PlataformaDbContext, Task<bool>> usar)
    {
        await using var primeiro = banco.Abrir();
        await using var segundo = banco.Abrir();
        var processo = await segundo.FixarConexaoAsync();
        await using var transacao = await primeiro.Banco.Database.BeginTransactionAsync(Cancelamento);

        Assert.True(await usar(primeiro.Banco));
        var espera = usar(segundo.Banco);
        await banco.EsperarBloqueioAsync(processo);
        await transacao.CommitAsync(Cancelamento);

        Assert.False(await espera);
    }

    private async Task SoOPrimeiroGravaAsync(Guid empresa, Action<MembroEquipe> mudar)
    {
        await using var primeiro = banco.Abrir(empresa);
        await using var segundo = banco.Abrir(empresa);
        mudar(await primeiro.Banco.MembrosEquipe.SingleAsync(Cancelamento));
        mudar(await segundo.Banco.MembrosEquipe.SingleAsync(Cancelamento));

        await primeiro.Banco.SaveChangesAsync(Cancelamento);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
            () => segundo.Banco.SaveChangesAsync(Cancelamento));
    }

    private async Task GravarPessoaAsync(params Func<Guid, object>[] tokens)
    {
        var empresa = Exemplos.Empresa();
        var pessoa = Exemplos.Pessoa(empresa);
        await banco.GravarAsync([empresa, pessoa, .. tokens.Select(t => t(pessoa.Id))]);
    }

    private async Task<(Guid Empresa, Guid Equipe, Guid Pessoa)> GravarEquipeAsync()
    {
        var empresa = Exemplos.Empresa();
        var (equipe, pessoa) = (Exemplos.Equipe(empresa), Exemplos.Pessoa(empresa));
        await banco.GravarAsync(empresa, equipe, pessoa);
        return (empresa.Id, equipe.Id, pessoa.Id);
    }
}
