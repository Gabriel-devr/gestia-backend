using System.Net;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Acesso;

public sealed class SegredosNoLogTests(ApiComBanco api) : IClassFixture<ApiComBanco>
{
    private const string NomeSigiloso = "Nome Sigiloso";

    // Versão e algoritmo do formato do PasswordHasher, iguais em todo hash que ele gera.
    private const string PrefixoDoHashDeSenha = "AQAAAAI";

    private static readonly string EmailRepetido = Exemplos.EmailNovo();

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Nada_sensivel_chega_ao_log_alem_do_link_de_nova_senha()
    {
        const string novaSenha = "trocada-9x8y7z";
        var pessoa = await api.CriarPessoaAsync();
        var sessao = await api.AbrirSessaoAsync(pessoa);
        var renovada = await SessaoDeTeste.LerAsync(await api.RenovarAsync(sessao.Cookie));
        await api.LerAsync("/api/me", renovada.Token);
        await api.EntrarAsync(pessoa.Email, "senha-errada-1a2b");
        await api.PostarAsync("/api/auth/esqueci-senha", new { email = pessoa.Email });
        var link = await api.Api.Log.EsperarAsync($"Link de nova senha de {pessoa.Id}");
        var token = link.Split("token=")[1];
        await api.PostarAsync("/api/auth/redefinir-senha", new { token, novaSenha });
        await ProvocarRecusaDoIndiceAsync(novaSenha);
        api.Relogio.Adiantar(TimeSpan.FromMinutes(1));
        await api.RenovarAsync(sessao.Cookie);
        await api.PostarAsync("/api/auth/sair", cookie: renovada.Cookie, token: renovada.Token);
        await api.Api.Log.EsperarAsync("POST /api/auth/sair respondeu 204");

        string[] sensiveis =
        [
            ApiComBanco.Senha, novaSenha, "senha-errada-1a2b", pessoa.Email, EmailRepetido, NomeSigiloso,
            PrefixoDoHashDeSenha,
            sessao.Token, sessao.Cookie, renovada.Token, renovada.Cookie, ApiDeTeste.ChaveDoJwt,
        ];
        var linhas = api.Api.Log.Linhas;
        Assert.All(sensiveis, s => Assert.DoesNotContain(
            linhas, l => l.Contains(s, StringComparison.OrdinalIgnoreCase)));
        Assert.Equal([link], linhas.Where(l => l.Contains(token, StringComparison.Ordinal)));
    }

    /// <summary>
    /// Dois cadastros simultâneos com o mesmo e-mail: o segundo passa pela checagem prévia e é recusado
    /// pelo índice. O EF registra essa exceção, e ela poderia trazer os valores da linha recusada.
    /// </summary>
    private async Task ProvocarRecusaDoIndiceAsync(string senha)
    {
        await using var primeiro = api.Banco.Abrir();
        var processo = await primeiro.FixarConexaoAsync();
        await using var transacao = await primeiro.Banco.Database.BeginTransactionAsync(Cancelamento);
        var empresa = Exemplos.Empresa();
        primeiro.Banco.AddRange(empresa, Exemplos.Pessoa(empresa, EmailRepetido));
        await primeiro.Banco.SaveChangesAsync(Cancelamento);

        var segundo = api.PostarAsync("/api/empresas/cadastro", new
        {
            empresa = new { nome = NomeSigiloso, cnpj = $"{Exemplos.HashNovo()[..12]}35" },
            admin = new { nome = NomeSigiloso, email = EmailRepetido, senha },
        });
        await api.Banco.EsperarParadosPorAsync(processo, 1);
        await transacao.CommitAsync(Cancelamento);

        Assert.Equal(HttpStatusCode.Conflict, (await segundo).StatusCode);
        // Sem esta linha no log, o teste não provaria nada sobre a exceção do banco.
        Assert.Contains(
            api.Api.Log.Linhas,
            l => l.Contains("23505", StringComparison.Ordinal)
                && l.Contains("IX_Usuario_EmailNormalizado", StringComparison.Ordinal));
    }
}
