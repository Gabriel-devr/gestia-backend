using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;
using Plataforma.Domain.Usuarios;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Acesso;

public sealed class LoginTests(ApiComBanco api) : IClassFixture<ApiComBanco>
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Abre_a_sessao_sem_diferenciar_maiusculas_no_email()
    {
        var pessoa = await api.CriarPessoaAsync();

        var resposta = await api.EntrarAsync($" {pessoa.Email.ToUpperInvariant()} ");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var sessao = await SessaoDeTeste.LerAsync(resposta);
        await resposta.ConferirJsonAsync($$"""
            {
              "token": "{{sessao.Token}}",
              "usuario": {
                "id": "{{pessoa.Id}}",
                "nome": "Pessoa",
                "email": "{{pessoa.Email}}",
                "papelSistema": "Usuario",
                "organizacaoId": "{{pessoa.OrganizacaoId}}"
              }
            }
            """);
    }

    [Fact]
    public async Task Grava_o_cookie_que_o_javascript_nao_le()
    {
        var pessoa = await api.CriarPessoaAsync();

        var cookie = SessaoDeTeste.CookieDe(await api.EntrarAsync(pessoa.Email))!;

        Assert.Equal("gestia.renovacao", cookie.Name.ToString());
        Assert.True(cookie.HttpOnly);
        Assert.True(cookie.Secure);
        Assert.Equal(SameSiteMode.Strict, cookie.SameSite);
        Assert.Equal("/api/auth", cookie.Path.ToString());
        Assert.Equal(TimeSpan.FromDays(7), cookie.MaxAge);
    }

    [Theory]
    [InlineData("errada")]
    [InlineData(" segredo123")]
    public async Task Senha_errada_e_email_sem_conta_respondem_igual(string senha)
    {
        var pessoa = await api.CriarPessoaAsync();
        const string recusa = """
            {
              "status": 401,
              "title": "Não autenticado",
              "detail": "E-mail ou senha incorretos.",
              "codigo": "credenciais_invalidas"
            }
            """;

        var senhaErrada = await api.EntrarAsync(pessoa.Email, senha);
        var semConta = await api.EntrarAsync(Exemplos.EmailNovo());

        await senhaErrada.ConferirProblemaAsync(HttpStatusCode.Unauthorized, recusa);
        await semConta.ConferirProblemaAsync(HttpStatusCode.Unauthorized, recusa);
        Assert.Null(SessaoDeTeste.CookieDe(senhaErrada));
    }

    [Theory]
    [InlineData(true, false, "Sua conta está desativada. Fale com o Admin.", "usuario_inativo")]
    [InlineData(false, true, "O acesso da sua empresa está suspenso.", "empresa_suspensa")]
    // Com as duas coisas, a empresa vem primeiro.
    [InlineData(true, true, "O acesso da sua empresa está suspenso.", "empresa_suspensa")]
    public async Task Conta_ou_empresa_sem_acesso_da_403(
        bool desativada, bool suspensa, string detalhe, string codigo)
    {
        var pessoa = await api.CriarPessoaAsync(ativa: !desativada, empresaSuspensa: suspensa);

        var resposta = await api.EntrarAsync(pessoa.Email);

        await resposta.ConferirProblemaAsync(HttpStatusCode.Forbidden, $$"""
            {
              "status": 403,
              "title": "Sem permissão",
              "detail": "{{detalhe}}",
              "codigo": "{{codigo}}"
            }
            """);
        Assert.Null(SessaoDeTeste.CookieDe(resposta));
    }

    [Fact]
    public async Task Senha_errada_nao_revela_que_a_conta_esta_desativada()
    {
        var pessoa = await api.CriarPessoaAsync(ativa: false);

        var resposta = await api.EntrarAsync(pessoa.Email, "errada");

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{ "email": " ", "senha": "" }""")]
    public async Task Campos_vazios_dao_400_com_todas_as_mensagens(string? corpo)
    {
        var resposta = await PostarTextoAsync(corpo);

        await resposta.ConferirProblemaAsync(HttpStatusCode.BadRequest, """
            {
              "status": 400,
              "title": "Dados inválidos",
              "detail": "Informe seu e-mail.",
              "errors": {
                "email": ["Informe seu e-mail."],
                "senha": ["Informe sua senha."]
              }
            }
            """);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("""{ "email": 1, "senha": "x" }""")]
    // O PostgreSQL recusa o caractere nulo, e sem tratamento isto seria um 500.
    [InlineData("""{ "email": "a\u0000@exemplo.com", "senha": "x" }""")]
    [InlineData("""{ "email": "\ud800@exemplo.com", "senha": "x" }""")]
    public async Task Corpo_ilegivel_da_400_sem_campos(string corpo)
    {
        var resposta = await PostarTextoAsync(corpo);

        await resposta.ConferirProblemaAsync(HttpStatusCode.BadRequest, """
            { "status": 400, "title": "Dados inválidos", "detail": "Dados inválidos." }
            """);
    }

    [Fact]
    public async Task Token_de_outra_sessao_no_pedido_nao_atrapalha()
    {
        var anterior = await api.CriarPessoaAsync();
        var nova = await api.CriarPessoaAsync();
        var sessao = await api.AbrirSessaoAsync(anterior);

        foreach (var token in new[] { sessao.Token, "nao-e-um-token" })
        {
            var resposta = await api.PostarAsync(
                "/api/auth/login",
                new { email = nova.Email, senha = ApiComBanco.Senha },
                token: token);
            var eu = await api.LerAsync("/api/me", (await SessaoDeTeste.LerAsync(resposta)).Token);

            Assert.Contains(
                nova.Id.ToString(), await eu.Content.ReadAsStringAsync(Cancelamento));
        }
    }

    [Fact]
    public async Task Senha_trocada_durante_o_login_nao_deixa_sessao_aberta()
    {
        var pessoa = await api.CriarPessoaAsync();
        await using var troca = api.Banco.Abrir();
        var processo = await troca.FixarConexaoAsync();
        await using var transacao = await troca.Banco.Database.BeginTransactionAsync(Cancelamento);
        await troca.Banco.Database.ExecuteSqlAsync(
            $"""UPDATE gestia."Usuario" SET "SenhaHash" = 'outro' WHERE "Id" = {pessoa.Id}""",
            Cancelamento);

        var login = api.EntrarAsync(pessoa.Email);
        await api.Banco.EsperarParadosPorAsync(processo, 1);
        await transacao.CommitAsync(Cancelamento);

        Assert.Equal(HttpStatusCode.Unauthorized, (await login).StatusCode);
    }

    [Fact]
    public async Task SuperAdmin_entra_sem_empresa()
    {
        var carlos = await api.CriarPessoaAsync(PapelSistema.SuperAdmin);

        var resposta = await api.EntrarAsync(carlos.Email);

        var texto = await resposta.Content.ReadAsStringAsync(Cancelamento);
        Assert.Contains("\"papelSistema\":\"SuperAdmin\",\"organizacaoId\":null", texto);
    }

    private Task<HttpResponseMessage> PostarTextoAsync(string? corpo) =>
        ApiComBanco.ClienteDe(api.Api).PostAsync(
            "/api/auth/login",
            corpo is null ? null : new StringContent(corpo, Encoding.UTF8, "application/json"),
            Cancelamento);
}
