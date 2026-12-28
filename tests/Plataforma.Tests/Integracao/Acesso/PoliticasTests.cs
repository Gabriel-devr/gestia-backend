using System.Net;
using Plataforma.Domain.Usuarios;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Acesso;

public sealed class PoliticasTests(ApiComBanco api) : IClassFixture<ApiComBanco>
{
    [Theory]
    [InlineData("Logado", true, true, true)]
    [InlineData("SuperAdmin", true, false, false)]
    [InlineData("DaEmpresa", false, true, true)]
    [InlineData("AdminDaEmpresa", false, true, false)]
    // Aqui, o Usuario não dirige equipe nenhuma.
    [InlineData("DirecaoOuAdmin", false, true, false)]
    public async Task Cada_politica_deixa_passar_so_os_seus_papeis(
        string politica, bool superAdmin, bool admin, bool usuario)
    {
        var endereco = $"/api/teste/politica/{politica}";
        foreach (var (papel, passa) in new[]
        {
            (PapelSistema.SuperAdmin, superAdmin),
            (PapelSistema.Admin, admin),
            (PapelSistema.Usuario, usuario),
        })
        {
            var sessao = await api.AbrirSessaoAsync(await api.CriarPessoaAsync(papel));

            var resposta = await api.LerAsync(endereco, sessao.Token);

            Assert.True(
                resposta.StatusCode == (passa ? HttpStatusCode.OK : HttpStatusCode.Forbidden),
                $"{papel} em {politica} recebeu {resposta.StatusCode}.");
        }

        Assert.Equal(
            HttpStatusCode.Unauthorized, (await api.LerAsync(endereco, token: null)).StatusCode);
    }

    [Theory]
    [InlineData(PapelSistema.Admin)]
    [InlineData(PapelSistema.SuperAdmin)]
    public async Task O_pedido_sabe_quem_pede_e_limita_o_banco_a_empresa(PapelSistema papel)
    {
        var pessoa = await api.CriarPessoaAsync(papel);
        var sessao = await api.AbrirSessaoAsync(pessoa);
        var empresa = pessoa.OrganizacaoId is { } id ? $"\"{id}\"" : "null";

        var resposta = await api.LerAsync("/api/teste/quem", sessao.Token);

        await resposta.ConferirJsonAsync($$"""
            {
              "id": "{{pessoa.Id}}",
              "papel": "{{papel}}",
              "organizacaoId": {{empresa}},
              "contexto": {{empresa}}
            }
            """);
    }
}
