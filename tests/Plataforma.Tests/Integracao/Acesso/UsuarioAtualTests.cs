using System.Net;
using System.Text.Json;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Acesso;

public sealed class UsuarioAtualTests(ApiComBanco api) : IClassFixture<ApiComBanco>
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Traz_as_equipes_abertas_com_a_direcao_primeiro()
    {
        var marina = await api.CriarPessoaAsync();
        var empresa = marina.OrganizacaoId!.Value;
        var colega = new Usuario(
            empresa, "Colega", Exemplos.EmailNovo(), PapelSistema.Usuario, Exemplos.Agora);
        colega.DefinirSenha("hash");
        // Quem está desativado ainda conta como membro.
        colega.Desativar();
        Equipe[] equipes =
        [
            .. new[] { "Jurídico", "Obras", "Ícaro", "Igor", "Antiga" }
                .Select(nome => new Equipe(empresa, nome, null, Exemplos.Agora)),
        ];
        var antiga = Vinculo(equipes[4], marina);
        antiga.Encerrar(Exemplos.Agora);
        await api.Banco.GravarAsync(
        [
            colega,
            .. equipes,
            Vinculo(equipes[0], marina, PapelEquipe.Diretor),
            Vinculo(equipes[1], marina),
            Vinculo(equipes[2], marina),
            Vinculo(equipes[3], marina),
            Vinculo(equipes[1], colega),
            antiga,
            Vinculo(equipes[4], colega),
        ]);
        var sessao = await api.AbrirSessaoAsync(marina);

        var resposta = await api.LerAsync("/api/me", sessao.Token);

        await resposta.ConferirJsonAsync($$"""
            {
              "id": "{{marina.Id}}",
              "nome": "Pessoa",
              "email": "{{marina.Email}}",
              "papelSistema": "Usuario",
              "organizacaoId": "{{empresa}}",
              "organizacaoNome": "Empresa",
              "equipes": [
                { "equipeId": "{{equipes[0].Id}}", "nome": "Jurídico", "papel": "Diretor", "totalMembros": 1 },
                { "equipeId": "{{equipes[2].Id}}", "nome": "Ícaro", "papel": "Colaborador", "totalMembros": 1 },
                { "equipeId": "{{equipes[3].Id}}", "nome": "Igor", "papel": "Colaborador", "totalMembros": 1 },
                { "equipeId": "{{equipes[1].Id}}", "nome": "Obras", "papel": "Colaborador", "totalMembros": 2 }
              ]
            }
            """);
    }

    [Fact]
    public async Task Vinculo_encerrado_some_sem_entrar_de_novo()
    {
        var pessoa = await api.CriarPessoaAsync();
        var equipe = new Equipe(pessoa.OrganizacaoId!.Value, "Obras", null, Exemplos.Agora);
        var vinculo = Vinculo(equipe, pessoa);
        await api.Banco.GravarAsync(equipe, vinculo);
        var sessao = await api.AbrirSessaoAsync(pessoa);
        Assert.Equal(1, await ContarEquipesAsync(sessao));

        await using (var escopo = api.Banco.Abrir(pessoa.OrganizacaoId))
        {
            var aberto = await escopo.Banco.MembrosEquipe.FindAsync(
                [equipe.Id, pessoa.Id], Cancelamento);
            aberto!.Encerrar(Exemplos.Agora);
            await escopo.Banco.SaveChangesAsync(Cancelamento);
        }

        Assert.Equal(0, await ContarEquipesAsync(sessao));
    }

    [Fact]
    public async Task SuperAdmin_vem_sem_empresa_nem_equipes()
    {
        var carlos = await api.CriarPessoaAsync(PapelSistema.SuperAdmin);
        var sessao = await api.AbrirSessaoAsync(carlos);

        var resposta = await api.LerAsync("/api/me", sessao.Token);

        await resposta.ConferirJsonAsync($$"""
            {
              "id": "{{carlos.Id}}",
              "nome": "Pessoa",
              "email": "{{carlos.Email}}",
              "papelSistema": "SuperAdmin",
              "organizacaoId": null,
              "organizacaoNome": null,
              "equipes": []
            }
            """);
    }

    [Fact]
    public async Task Sem_token_da_401()
    {
        var resposta = await api.LerAsync("/api/me", token: null);

        await resposta.ConferirProblemaAsync(HttpStatusCode.Unauthorized, """
            {
              "status": 401,
              "title": "Não autenticado",
              "detail": "Entre de novo para continuar."
            }
            """);
    }

    private static MembroEquipe Vinculo(
        Equipe equipe, Usuario pessoa, PapelEquipe papel = PapelEquipe.Colaborador) =>
        new(equipe.Id, pessoa.Id, papel, Exemplos.Agora);

    private async Task<int> ContarEquipesAsync(SessaoDeTeste sessao)
    {
        var resposta = await api.LerAsync("/api/me", sessao.Token);
        return JsonDocument.Parse(await resposta.Content.ReadAsStringAsync(Cancelamento))
            .RootElement.GetProperty("equipes").GetArrayLength();
    }
}
