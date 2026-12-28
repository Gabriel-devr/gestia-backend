using System.Net;
using Microsoft.EntityFrameworkCore;
using Plataforma.Domain.Auditoria;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Equipes;

/// <summary>Listar, criar, ler e editar equipes.</summary>
public sealed class EquipesTests(ApiComBanco api) : IClassFixture<ApiComBanco>
{
    private const string NomeRepetido = "Já existe uma equipe com este nome.";
    private const string MembroInvalido = "Escolha só pessoas ativas da empresa.";
    private const string SemDiretor = "Inclua ao menos um diretor na equipe.";

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Admin_ve_todas_por_nome_e_o_Diretor_as_que_dirige()
    {
        var empresa = await api.CriarEmpresaAsync();
        var igor = await empresa.PessoaAsync("Igor");
        var icaro = await empresa.PessoaAsync("Ícaro", ativa: false);
        var zelia = await empresa.PessoaAsync("Zélia");
        var obras = await empresa.EquipeAsync("Obras", (igor, PapelEquipe.Colaborador));
        var agua = await empresa.EquipeAsync(
            "Água",
            (zelia, PapelEquipe.Colaborador), (igor, PapelEquipe.Diretor), (icaro, PapelEquipe.Diretor));
        var antiga = await empresa.EquipeAsync(
            "Antiga", (igor, PapelEquipe.Diretor), (zelia, PapelEquipe.Diretor));
        await api.MudarComoAsync(empresa.Id, async b => (await b.MembrosEquipe
            .SingleAsync(m => m.EquipeId == antiga && m.UsuarioId == igor.Id, Cancelamento))
            .Encerrar(Exemplos.Agora));

        // Quem está desativado aparece e conta; quem saiu, não.
        var daAgua = $$"""
            {
              "id": "{{agua}}", "nome": "Água", "descricao": "", "ativa": true,
              "diretores": [
                { "id": "{{icaro.Id}}", "nome": "Ícaro" },
                { "id": "{{igor.Id}}", "nome": "Igor" }
              ],
              "totalMembros": 3
            }
            """;
        await (await api.LerAsync("/api/equipes", await TokenAsync(empresa.Admin)))
            .ConferirJsonAsync($$"""
                [
                  {{daAgua}},
                  {
                    "id": "{{antiga}}", "nome": "Antiga", "descricao": "", "ativa": true,
                    "diretores": [{ "id": "{{zelia.Id}}", "nome": "Zélia" }],
                    "totalMembros": 1
                  },
                  {
                    "id": "{{obras}}", "nome": "Obras", "descricao": "", "ativa": true,
                    "diretores": [],
                    "totalMembros": 1
                  }
                ]
                """);
        await (await api.LerAsync("/api/equipes", await TokenAsync(igor)))
            .ConferirJsonAsync($"[{daAgua}]");
    }

    [Fact]
    public async Task Listas_usam_o_mesmo_numero_de_consultas_com_mais_linhas()
    {
        var empresa = await api.CriarEmpresaAsync();
        var token = await TokenAsync(empresa.Admin);
        await using var contada = new ApiDeTeste(
            api.Banco, ("Logging:LogLevel:Microsoft.EntityFrameworkCore.Database.Command", "Information"));
        using var cliente = ApiComBanco.ClienteDe(contada);
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", token);
        var primeira = await empresa.EquipeAsync(
            "Primeira", (await empresa.PessoaAsync("Ana"), PapelEquipe.Diretor));
        string[] listas = ["/api/equipes", "/api/usuarios", $"/api/equipes/{primeira}/membros"];
        // A primeira leitura também confere a sessão no banco.
        await cliente.GetAsync("/api/me", Cancelamento);

        var antes = await ContarAsync();
        foreach (var nome in new[] { "Bia", "Caio", "Davi" })
        {
            var pessoa = await empresa.PessoaAsync(nome);
            await empresa.EquipeAsync(nome, (pessoa, PapelEquipe.Diretor));
            await api.Banco.GravarComEmpresaAsync(empresa.Id, new MembroEquipe(
                primeira, pessoa.Id, PapelEquipe.Colaborador, Exemplos.Agora));
        }

        var depois = await ContarAsync();

        Assert.All(antes, quantas => Assert.InRange(quantas, 1, 3));
        Assert.Equal(antes, depois);

        async Task<List<int>> ContarAsync()
        {
            var consultas = new List<int>();
            foreach (var lista in listas)
            {
                var inicio = Total();
                Assert.Equal(
                    HttpStatusCode.OK, (await cliente.GetAsync(lista, Cancelamento)).StatusCode);
                consultas.Add(Total() - inicio);
            }

            return consultas;
        }

        int Total() => contada.Log.Linhas.Count(
            l => l.StartsWith("Executed DbCommand", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Quem_cria_como_Diretor_entra_dirigindo_seja_qual_for_a_entrada_dele()
    {
        var empresa = await api.CriarEmpresaAsync();
        var beatriz = await empresa.PessoaAsync("Beatriz");
        var vitor = await empresa.PessoaAsync("Vitor");
        await empresa.EquipeAsync("Compras", (beatriz, PapelEquipe.Diretor));
        var token = await TokenAsync(beatriz);

        var resposta = await CriarAsync(
            token,
            new
            {
                nome = " Frota ",
                descricao = " Carros ",
                membros = new[]
                {
                    Membro(vitor, "Diretor"), Membro(beatriz, "Colaborador"),
                    Membro(vitor, "Colaborador"),
                },
            });

        var corpo = await resposta.LerCorpoAsync(HttpStatusCode.Created);
        var (id, membros) = (corpo.GetProperty("id").GetGuid(), corpo.GetProperty("membros"));
        var entrada = membros[0].GetProperty("entrouEm").GetRawText();
        await resposta.ConferirJsonAsync($$"""
            {
              "id": "{{id}}", "nome": "Frota", "descricao": "Carros", "ativa": true,
              "diretores": [{ "id": "{{beatriz.Id}}", "nome": "Beatriz" }],
              "totalMembros": 2,
              "membros": [
                {
                  "usuarioId": "{{beatriz.Id}}", "nome": "Beatriz", "email": "{{beatriz.Email}}",
                  "papel": "Diretor", "ativo": true, "entrouEm": {{entrada}},
                  "podeRedefinirSenha": false
                },
                {
                  "usuarioId": "{{vitor.Id}}", "nome": "Vitor", "email": "{{vitor.Email}}",
                  "papel": "Colaborador", "ativo": true, "entrouEm": {{entrada}},
                  "podeRedefinirSenha": true
                }
              ]
            }
            """);
        Assert.Matches(@"^""\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d\.\d{3}Z""$", entrada);
        await (await api.LerAsync($"/api/equipes/{id}", token))
            .ConferirJsonAsync(corpo.GetRawText());
        var eu = await (await api.LerAsync("/api/me", token)).LerCorpoAsync();
        Assert.Equal(
            ["Compras", "Frota"],
            eu.GetProperty("equipes").EnumerateArray().Select(e => e.GetProperty("nome").GetString()));

        await using var escopo = api.Banco.Abrir(empresa.Id);
        var registros = await escopo.Banco.LogsAuditoria
            .Where(l => l.EntidadeId == id).ToListAsync(Cancelamento);
        Assert.Equal(3, registros.Count);
        Assert.All(registros, r => Assert.Equal((AcaoAuditoria.Criou, beatriz.Id), (r.Acao, r.UsuarioId)));
        Assert.DoesNotContain(registros, r => r.Dados.Contains("Carros", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Empresa_nova_cria_a_primeira_equipe_vazia_e_depois_precisa_de_diretor()
    {
        var empresa = await api.CriarEmpresaAsync();
        var token = await TokenAsync(empresa.Admin);
        // Conta desativada não teria como dirigir, então ainda não conta.
        await empresa.PessoaAsync("Desativada", ativa: false);

        var primeira = await CriarAsync(token, new { nome = "Primeira" });

        var id = (await primeira.LerCorpoAsync(HttpStatusCode.Created)).GetProperty("id").GetGuid();
        await primeira.ConferirJsonAsync($$"""
            {
              "id": "{{id}}", "nome": "Primeira", "descricao": "", "ativa": true,
              "diretores": [], "totalMembros": 0, "membros": []
            }
            """);

        var ana = await empresa.PessoaAsync("Ana");
        await (await CriarAsync(token, new { nome = "Segunda", membros = Array.Empty<object>() }))
            .ConferirCamposAsync(("membros", SemDiretor));
        await (await CriarAsync(
                token, new { nome = "Segunda", membros = new[] { Membro(ana, "Colaborador") } }))
            .ConferirCamposAsync(("membros", SemDiretor));
        // O Admin não vira membro, então não serve de diretor.
        await (await CriarAsync(
                token, new { nome = "Segunda", membros = new[] { Membro(empresa.Admin, "Diretor") } }))
            .ConferirCamposAsync(("membros", SemDiretor));
        var segunda = await CriarAsync(
            token, new { nome = "Segunda", membros = new[] { Membro(ana, "Diretor") } });
        Assert.Equal(
            1, (await segunda.LerCorpoAsync(HttpStatusCode.Created)).GetProperty("totalMembros").GetInt32());
    }

    [Fact]
    public async Task Membro_invalido_recusa_a_equipe_inteira()
    {
        var empresa = await api.CriarEmpresaAsync();
        var ana = await empresa.PessoaAsync("Ana");
        var desativada = await empresa.PessoaAsync("Desativada", ativa: false);
        var deFora = await (await api.CriarEmpresaAsync()).PessoaAsync("De fora");
        var token = await TokenAsync(empresa.Admin);
        object?[] invalidos =
        [
            Membro(desativada, "Colaborador"),
            Membro(deFora, "Colaborador"),
            Membro(ana, "Gerente"),
            Membro(ana, "0"),
            new { usuarioId = "ana", papel = "Diretor" },
            new { },
            null,
        ];

        foreach (var invalido in invalidos)
        {
            // A entrada válida seguinte não salva a errada.
            var resposta = await CriarAsync(
                token, new { nome = "Frota", membros = new[] { invalido, Membro(ana, "Diretor") } });
            await resposta.ConferirCamposAsync(("membros", MembroInvalido));
        }

        await using var escopo = api.Banco.Abrir(empresa.Id);
        Assert.False(await escopo.Banco.Equipes.AnyAsync(Cancelamento));
    }

    [Fact]
    public async Task Nome_e_conferido_antes_dos_membros()
    {
        var empresa = await api.CriarEmpresaAsync();
        await empresa.EquipeAsync("Ação");
        var token = await TokenAsync(empresa.Admin);
        var membros = new[] { new { usuarioId = "x", papel = "y" } };

        await (await api.PostarAsync("/api/equipes", token: token))
            .ConferirCamposAsync(("nome", "Informe o nome da equipe."));
        await (await CriarAsync(token, new { nome = "  ", membros }))
            .ConferirCamposAsync(("nome", "Informe o nome da equipe."));
        await (await CriarAsync(
                token, new { nome = new string('a', 121), descricao = new string('a', 501), membros }))
            .ConferirCamposAsync(
                ("nome", "Use no máximo 120 caracteres."),
                ("descricao", "Use no máximo 500 caracteres."));
        await (await CriarAsync(token, new { nome = " AÇÃO ", membros }))
            .ConferirRecusaAsync(HttpStatusCode.Conflict, "Conflito", NomeRepetido);
    }

    [Fact]
    public async Task O_mesmo_nome_serve_em_outra_empresa()
    {
        await (await api.CriarEmpresaAsync()).EquipeAsync("Frota");
        var token = await TokenAsync((await api.CriarEmpresaAsync()).Admin);

        Assert.Equal(
            HttpStatusCode.Created, (await CriarAsync(token, new { nome = "Frota" })).StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Nome_gravado_ao_mesmo_tempo_por_outro_pedido_da_409(bool criando)
    {
        var empresa = await api.CriarEmpresaAsync();
        var equipe = await empresa.EquipeAsync("Compras");
        var token = await TokenAsync(empresa.Admin);
        await using var outro = api.Banco.Abrir();
        var processo = await outro.FixarConexaoAsync();
        await using var transacao = await outro.Banco.Database.BeginTransactionAsync(Cancelamento);
        outro.Banco.Add(new Equipe(empresa.Id, "Frota", null, Exemplos.Agora));
        await outro.Banco.SaveChangesAsync(Cancelamento);

        // O outro ainda não terminou, então a checagem prévia não o vê.
        var pedido = criando
            ? CriarAsync(token, new { nome = "frota" })
            : EditarAsync(token, equipe, new { nome = "frota" });
        await api.Banco.EsperarParadosPorAsync(processo, 1);
        await transacao.CommitAsync(Cancelamento);

        await (await pedido).ConferirRecusaAsync(HttpStatusCode.Conflict, "Conflito", NomeRepetido);
    }

    [Fact]
    public async Task Editar_muda_nome_e_descricao_e_aceita_o_proprio_nome()
    {
        var empresa = await api.CriarEmpresaAsync();
        var ana = await empresa.PessoaAsync("Ana");
        var equipe = await empresa.EquipeAsync("Compras", (ana, PapelEquipe.Diretor));
        await empresa.EquipeAsync("Jurídico");
        var token = await TokenAsync(empresa.Admin);

        var resposta = await EditarAsync(
            token, equipe, new { nome = " COMPRAS ", descricao = " Cotações " });

        await resposta.ConferirJsonAsync($$"""
            {
              "id": "{{equipe}}", "nome": "COMPRAS", "descricao": "Cotações", "ativa": true,
              "diretores": [{ "id": "{{ana.Id}}", "nome": "Ana" }],
              "totalMembros": 1,
              "membros": [
                {
                  "usuarioId": "{{ana.Id}}", "nome": "Ana", "email": "{{ana.Email}}",
                  "papel": "Diretor", "ativo": true, "entrouEm": "2026-12-22T12:00:00.000Z",
                  "podeRedefinirSenha": true
                }
              ]
            }
            """);
        await (await EditarAsync(token, equipe, new { nome = "jurídico" }))
            .ConferirRecusaAsync(HttpStatusCode.Conflict, "Conflito", NomeRepetido);
        await (await EditarAsync(token, equipe, new { descricao = "Sem nome" }))
            .ConferirCamposAsync(("nome", "Informe o nome da equipe."));
        // Sem a descrição, ela fica vazia.
        var semDescricao = await EditarAsync(token, equipe, new { nome = "Compras" });
        Assert.Equal("", (await semDescricao.LerCorpoAsync()).GetProperty("descricao").GetString());

        await using var escopo = api.Banco.Abrir(empresa.Id);
        var registros = await escopo.Banco.LogsAuditoria
            .Where(l => l.EntidadeId == equipe && l.Acao == AcaoAuditoria.Alterou)
            .ToListAsync(Cancelamento);
        Assert.Equal(2, registros.Count);
        Assert.All(registros, r => Assert.Equal(empresa.Admin.Id, r.UsuarioId));
    }

    private static object Membro(Usuario pessoa, string papel) =>
        new { usuarioId = pessoa.Id, papel };

    private async Task<string> TokenAsync(Usuario pessoa) =>
        (await api.AbrirSessaoAsync(pessoa)).Token;

    private Task<HttpResponseMessage> CriarAsync(string token, object dados) =>
        api.PostarAsync("/api/equipes", dados, token: token);

    private Task<HttpResponseMessage> EditarAsync(string token, Guid equipe, object dados) =>
        api.EnviarAsync(HttpMethod.Put, $"/api/equipes/{equipe}", dados, token: token);
}
