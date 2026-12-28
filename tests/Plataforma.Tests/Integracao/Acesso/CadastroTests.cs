using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Domain.Auditoria;
using Plataforma.Domain.Organizacoes;
using Plataforma.Domain.Usuarios;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Acesso;

public sealed class CadastroTests(ApiComBanco api) : IClassFixture<ApiComBanco>
{
    private const string CnpjRepetido = """
        {
          "status": 409,
          "title": "Conflito",
          "detail": "Este CNPJ já tem cadastro.",
          "codigo": "cnpj_cadastrado"
        }
        """;

    private const string EmailRepetido = """
        {
          "status": 409,
          "title": "Conflito",
          "detail": "Este e-mail já está em uso.",
          "codigo": "email_cadastrado"
        }
        """;

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Cria_a_empresa_e_entrega_uma_sessao_de_Admin()
    {
        var email = Exemplos.EmailNovo();

        var resposta = await CadastrarAsync(CnpjNovo(), $" {email} ", " Nova ", " Ana ");

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var sessao = await SessaoDeTeste.LerAsync(resposta);
        var eu = await api.LerAsync("/api/me", sessao.Token);
        var corpo = JsonDocument.Parse(await eu.Content.ReadAsStringAsync(Cancelamento)).RootElement;
        var (id, empresa) = (
            corpo.GetProperty("id").GetGuid(), corpo.GetProperty("organizacaoId").GetGuid());
        await eu.ConferirJsonAsync($$"""
            {
              "id": "{{id}}",
              "nome": "Ana",
              "email": "{{email}}",
              "papelSistema": "Admin",
              "organizacaoId": "{{empresa}}",
              "organizacaoNome": "Nova",
              "equipes": []
            }
            """);
        Assert.Equal(HttpStatusCode.OK, (await api.EntrarAsync(email)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.RenovarAsync(sessao.Cookie)).StatusCode);

        await using var escopo = api.Banco.Abrir(empresa);
        var registros = await escopo.Banco.LogsAuditoria.OrderBy(l => l.Entidade)
            .ToListAsync(Cancelamento);
        Assert.Equal(
            [(nameof(Organizacao), empresa), (nameof(Usuario), id)],
            registros.Select(r => (r.Entidade, r.EntidadeId)));
        Assert.All(registros, r => Assert.Equal((AcaoAuditoria.Criou, null), (r.Acao, r.UsuarioId)));
    }

    [Fact]
    public async Task Recusa_cnpj_e_email_repetidos_nesta_ordem()
    {
        var (cnpj, email) = (CnpjNovo(), Exemplos.EmailNovo());
        await SessaoDeTeste.LerAsync(await CadastrarAsync(cnpj, email));

        var osDois = await CadastrarAsync(Cnpj.Formatar(cnpj).ToLowerInvariant(), email);
        var soOEmail = await CadastrarAsync(CnpjNovo(), email.ToUpperInvariant());

        await osDois.ConferirProblemaAsync(HttpStatusCode.Conflict, CnpjRepetido);
        await soOEmail.ConferirProblemaAsync(HttpStatusCode.Conflict, EmailRepetido);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Cadastro_simultaneo_que_passou_pela_checagem_tambem_da_409(bool mesmoCnpj)
    {
        var (cnpj, email) = (CnpjNovo(), Exemplos.EmailNovo());
        await using var primeiro = api.Banco.Abrir();
        var processo = await primeiro.FixarConexaoAsync();
        await using var transacao = await primeiro.Banco.Database.BeginTransactionAsync(Cancelamento);
        var empresa = Exemplos.Empresa(mesmoCnpj ? cnpj : null);
        primeiro.Banco.AddRange(empresa, Exemplos.Pessoa(empresa, mesmoCnpj ? null : email));
        await primeiro.Banco.SaveChangesAsync(Cancelamento);

        // O primeiro ainda não terminou, então a checagem prévia do segundo não o vê.
        var segundo = CadastrarAsync(cnpj, email);
        await api.Banco.EsperarParadosPorAsync(processo, 1);
        await transacao.CommitAsync(Cancelamento);

        await (await segundo).ConferirProblemaAsync(
            HttpStatusCode.Conflict, mesmoCnpj ? CnpjRepetido : EmailRepetido);
        await using var escopo = api.Banco.Abrir();
        Assert.Equal(
            mesmoCnpj ? 1 : 0,
            await escopo.Banco.Organizacoes.IgnoreQueryFilters([Filtros.Organizacao])
                .CountAsync(o => o.Cnpj == cnpj, Cancelamento));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""
        {
          "empresa": { "nome": " ", "cnpj": "123" },
          "admin": { "nome": "", "email": "ana@nova", "senha": "12345678" }
        }
        """)]
    public async Task Aponta_todos_os_campos_com_as_chaves_da_tela(string corpo)
    {
        var resposta = await api.PostarAsync(
            "/api/empresas/cadastro", JsonDocument.Parse(corpo).RootElement);

        await resposta.ConferirProblemaAsync(HttpStatusCode.BadRequest, """
            {
              "status": 400,
              "title": "Dados inválidos",
              "detail": "Informe o nome da empresa.",
              "errors": {
                "empresa.nome": ["Informe o nome da empresa."],
                "empresa.cnpj": ["Informe um CNPJ válido."],
                "admin.nome": ["Informe seu nome."],
                "admin.email": ["Informe um e-mail válido."],
                "admin.senha": ["Use pelo menos 8 caracteres, com letras e números."]
              }
            }
            """);
    }

    [Fact]
    public async Task Texto_maior_que_a_coluna_da_400_no_campo()
    {
        var email = $"{new string('a', 250)}@exemplo.com";

        var resposta = await CadastrarAsync(CnpjNovo(), email, new string('a', 201), "Ana");

        await resposta.ConferirProblemaAsync(HttpStatusCode.BadRequest, """
            {
              "status": 400,
              "title": "Dados inválidos",
              "detail": "Use no máximo 200 caracteres.",
              "errors": {
                "empresa.nome": ["Use no máximo 200 caracteres."],
                "admin.email": ["Use no máximo 254 caracteres."]
              }
            }
            """);
    }

    /// <summary>Com letras, aceitas nas doze primeiras posições.</summary>
    private static string CnpjNovo() => $"{Exemplos.HashNovo()[..12]}35".ToUpperInvariant();

    private Task<HttpResponseMessage> CadastrarAsync(
        string cnpj, string email, string empresa = "Nova", string admin = "Ana") =>
        api.PostarAsync("/api/empresas/cadastro", new
        {
            empresa = new { nome = empresa, cnpj },
            admin = new { nome = admin, email, senha = ApiComBanco.Senha },
        });
}
