using System.Net;
using Microsoft.EntityFrameworkCore;
using Plataforma.Domain.Auditoria;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Usuarios;

/// <summary>Listar e cadastrar pessoas.</summary>
public sealed class PessoasTests(ApiComBanco api) : IClassFixture<ApiComBanco>
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Lista_traz_todos_por_nome_e_as_opcoes_so_quem_pode_entrar_em_equipe()
    {
        var empresa = await api.CriarEmpresaAsync();
        var igor = await empresa.PessoaAsync("Igor");
        var icaro = await empresa.PessoaAsync("Ícaro");
        var ana = await empresa.PessoaAsync("Ana", ativa: false);
        var obras = await empresa.EquipeAsync("Obras", (igor, PapelEquipe.Diretor));
        var agua = await empresa.EquipeAsync("Água", (igor, PapelEquipe.Colaborador));
        var bens = await empresa.EquipeAsync("Bens", (igor, PapelEquipe.Colaborador));
        await (await api.CriarEmpresaAsync()).PessoaAsync("De fora");
        var token = await TokenAsync(empresa.Admin);

        await (await api.LerAsync("/api/usuarios", token)).ConferirJsonAsync($$"""
            [
              {
                "id": "{{ana.Id}}", "nome": "Ana", "email": "{{ana.Email}}",
                "papelSistema": "Usuario", "ativo": false,
                "criadoEm": "2026-12-22T12:00:00.000Z", "equipes": []
              },
              {
                "id": "{{icaro.Id}}", "nome": "Ícaro", "email": "{{icaro.Email}}",
                "papelSistema": "Usuario", "ativo": true,
                "criadoEm": "2026-12-22T12:00:00.000Z", "equipes": []
              },
              {
                "id": "{{igor.Id}}", "nome": "Igor", "email": "{{igor.Email}}",
                "papelSistema": "Usuario", "ativo": true,
                "criadoEm": "2026-12-22T12:00:00.000Z",
                "equipes": [
                  { "equipeId": "{{obras}}", "nome": "Obras", "papel": "Diretor" },
                  { "equipeId": "{{agua}}", "nome": "Água", "papel": "Colaborador" },
                  { "equipeId": "{{bens}}", "nome": "Bens", "papel": "Colaborador" }
                ]
              },
              {
                "id": "{{empresa.Admin.Id}}", "nome": "Pessoa", "email": "{{empresa.Admin.Email}}",
                "papelSistema": "Admin", "ativo": true,
                "criadoEm": "2026-12-22T12:00:00.000Z", "equipes": []
              }
            ]
            """);
        await (await api.LerAsync("/api/usuarios/opcoes", token)).ConferirJsonAsync($$"""
            [
              { "id": "{{icaro.Id}}", "nome": "Ícaro", "email": "{{icaro.Email}}" },
              { "id": "{{igor.Id}}", "nome": "Igor", "email": "{{igor.Email}}" }
            ]
            """);
    }

    [Fact]
    public async Task A_pessoa_cadastrada_entra_na_hora_com_a_senha_inicial()
    {
        var empresa = await api.CriarEmpresaAsync();
        var beatriz = await empresa.PessoaAsync("Beatriz");
        var compras = await empresa.EquipeAsync("Compras", (beatriz, PapelEquipe.Diretor));
        var email = Exemplos.EmailNovo();

        var resposta = await CadastrarAsync(
            beatriz, Dados(compras) with { Nome = " Joana ", Email = $" {email} " });

        var corpo = await resposta.LerCorpoAsync(HttpStatusCode.Created);
        var id = corpo.GetProperty("id").GetGuid();
        await resposta.ConferirJsonAsync($$"""
            {
              "id": "{{id}}", "nome": "Joana", "email": "{{email}}",
              "papelSistema": "Usuario", "ativo": true,
              "criadoEm": {{corpo.GetProperty("criadoEm").GetRawText()}},
              "equipes": [{ "equipeId": "{{compras}}", "nome": "Compras", "papel": "Colaborador" }]
            }
            """);
        var sessao = await SessaoDeTeste.LerAsync(await api.EntrarAsync(email, "inicial123"));
        var eu = await (await api.LerAsync("/api/me", sessao.Token)).LerCorpoAsync();
        Assert.Equal(empresa.Id, eu.GetProperty("organizacaoId").GetGuid());
        Assert.Equal(2, eu.GetProperty("equipes")[0].GetProperty("totalMembros").GetInt32());

        await using var escopo = api.Banco.Abrir(empresa.Id);
        var registro = await escopo.Banco.LogsAuditoria.SingleAsync(
            l => l.EntidadeId == id, Cancelamento);
        Assert.Equal((AcaoAuditoria.Criou, beatriz.Id), (registro.Acao, registro.UsuarioId));
        Assert.DoesNotContain("Joana", registro.Dados, StringComparison.Ordinal);
        Assert.DoesNotContain(email, registro.Dados, StringComparison.Ordinal);
    }

    [Fact]
    public async Task O_Diretor_so_cadastra_nas_equipes_que_dirige_e_o_Admin_em_qualquer_uma()
    {
        var empresa = await api.CriarEmpresaAsync();
        var beatriz = await empresa.PessoaAsync("Beatriz");
        await empresa.EquipeAsync("Compras", (beatriz, PapelEquipe.Diretor));
        var juridico = await empresa.EquipeAsync("Jurídico", (beatriz, PapelEquipe.Colaborador));
        var deFora = await (await api.CriarEmpresaAsync()).EquipeAsync("De fora");

        await (await CadastrarAsync(beatriz, Dados(juridico))).ConferirRecusaAsync(
            HttpStatusCode.Forbidden, "Sem permissão", "Você só cadastra pessoas nas equipes que dirige.");
        Assert.Equal(
            HttpStatusCode.Created, (await CadastrarAsync(empresa.Admin, Dados(juridico))).StatusCode);
        foreach (var equipe in new[] { $"{deFora}", "compras" })
        {
            foreach (var quem in new[] { beatriz, empresa.Admin })
            {
                await (await CadastrarAsync(quem, Dados(deFora) with { EquipeId = equipe }))
                    .ConferirRecusaAsync(
                        HttpStatusCode.NotFound, "Não encontrado", "Esta equipe não existe.");
            }
        }
    }

    [Fact]
    public async Task Aponta_os_campos_na_ordem_da_tela()
    {
        var empresa = await api.CriarEmpresaAsync();
        var token = await TokenAsync(empresa.Admin);
        const string senhaFraca = "Use pelo menos 8 caracteres, com letras e números.";

        await (await api.PostarAsync("/api/usuarios", token: token)).ConferirCamposAsync(
            ("nome", "Informe o nome."),
            ("email", "Informe um e-mail válido."),
            ("equipeId", "Escolha a equipe."),
            ("papel", "Escolha o papel."),
            ("senha", senhaFraca));
        // Os campos vêm antes da equipe, que não existe.
        await (await CadastrarAsync(
                empresa.Admin,
                Dados(Guid.NewGuid()) with
                {
                    Nome = new string('a', 201),
                    Email = $"{new string('a', 250)}@exemplo.com",
                }))
            .ConferirCamposAsync(
                ("nome", "Use no máximo 200 caracteres."), ("email", "Use no máximo 254 caracteres."));
    }

    [Fact]
    public async Task Email_de_qualquer_empresa_ja_usado_da_409()
    {
        var empresa = await api.CriarEmpresaAsync();
        var equipe = await empresa.EquipeAsync("Compras");
        var deFora = await (await api.CriarEmpresaAsync()).PessoaAsync("De fora");

        await ConferirEmailRepetidoAsync(await CadastrarAsync(
            empresa.Admin, Dados(equipe) with { Email = deFora.Email.ToUpperInvariant() }));
    }

    [Fact]
    public async Task Email_gravado_ao_mesmo_tempo_por_outro_pedido_da_409_e_nao_deixa_vinculo()
    {
        var empresa = await api.CriarEmpresaAsync();
        var equipe = await empresa.EquipeAsync("Compras");
        var dados = Dados(equipe);
        await using var outro = api.Banco.Abrir();
        var processo = await outro.FixarConexaoAsync();
        await using var transacao = await outro.Banco.Database.BeginTransactionAsync(Cancelamento);
        var outraEmpresa = Exemplos.Empresa();
        outro.Banco.AddRange(outraEmpresa, Exemplos.Pessoa(outraEmpresa, dados.Email));
        await outro.Banco.SaveChangesAsync(Cancelamento);

        // O outro ainda não terminou, então a checagem prévia não o vê.
        var pedido = CadastrarAsync(empresa.Admin, dados);
        await api.Banco.EsperarParadosPorAsync(processo, 1);
        await transacao.CommitAsync(Cancelamento);

        await ConferirEmailRepetidoAsync(await pedido);
        await using var escopo = api.Banco.Abrir(empresa.Id);
        Assert.False(await escopo.Banco.MembrosEquipe.AnyAsync(Cancelamento));
    }

    private static Task ConferirEmailRepetidoAsync(HttpResponseMessage resposta) =>
        resposta.ConferirProblemaAsync(HttpStatusCode.Conflict, """
            {
              "status": 409,
              "title": "Conflito",
              "detail": "Este e-mail já está em uso.",
              "codigo": "email_cadastrado"
            }
            """);

    private static NovaPessoa Dados(Guid equipe) =>
        new("Joana", Exemplos.EmailNovo(), $"{equipe}", "Colaborador", "inicial123");

    private async Task<string> TokenAsync(Usuario pessoa) =>
        (await api.AbrirSessaoAsync(pessoa)).Token;

    private async Task<HttpResponseMessage> CadastrarAsync(Usuario quem, NovaPessoa dados) =>
        await api.PostarAsync("/api/usuarios", dados, token: await TokenAsync(quem));

    private sealed record NovaPessoa(
        string Nome, string Email, string EquipeId, string Papel, string Senha);
}
