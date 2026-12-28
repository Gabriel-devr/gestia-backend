using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Equipes;

public sealed class AcessoPorEquipeTests(ApiComBanco api) : IClassFixture<ApiComBanco>
{
    private const string EquipeNaoExiste = "Esta equipe não existe.";
    private const string SemPermissao = "Seu papel não permite esta ação.";

    [Theory]
    [InlineData("DiretorDaEquipe", 403, 200, 403, 403)]
    [InlineData("MembroDaEquipe", 403, 200, 200, 403)]
    [InlineData("GestaoDaEquipe", 200, 200, 403, 403)]
    [InlineData("LeituraDaEquipe", 200, 200, 200, 403)]
    public async Task Cada_politica_olha_o_papel_na_equipe_do_endereco(
        string politica, int admin, int diretor, int colaborador, int diretorDeOutra)
    {
        var elenco = await CriarElencoAsync();
        var endereco = $"/api/teste/equipes/{elenco.Equipe}/{politica}";

        await ConferirAsync(elenco.Admin, admin, "");
        await ConferirAsync(elenco.Diretor, diretor, "Diretor");
        await ConferirAsync(elenco.Colaborador, colaborador, "Colaborador");
        await ConferirAsync(elenco.DiretorDeOutra, diretorDeOutra, "");
        await RecusarAsync(elenco.SuperAdmin, HttpStatusCode.Forbidden, SemPermissao);
        await RecusarAsync(elenco.AdminDeFora, HttpStatusCode.NotFound, EquipeNaoExiste);
        Assert.Equal(
            HttpStatusCode.Unauthorized, (await api.LerAsync(endereco, token: null)).StatusCode);

        async Task ConferirAsync(string token, int status, string papel)
        {
            if (status == 403)
            {
                await RecusarAsync(token, HttpStatusCode.Forbidden, SemPermissao);
                return;
            }

            var corpo = await (await api.LerAsync(endereco, token)).LerCorpoAsync();
            Assert.Equal(elenco.Equipe, corpo.GetProperty("id").GetGuid());
            Assert.Equal(papel, corpo.GetProperty("papel").GetString());
        }

        async Task RecusarAsync(string token, HttpStatusCode status, string detalhe) =>
            await (await api.LerAsync(endereco, token)).ConferirRecusaAsync(
                status, status == HttpStatusCode.NotFound ? "Não encontrado" : "Sem permissão", detalhe);
    }

    /// <summary>
    /// Os pedidos vão sem corpo ou contra o último diretor. Um 400 ou 409 mostra que a pessoa passou pela
    /// política, sem que nada mude.
    /// </summary>
    [Theory]
    [InlineData("GET", "/equipes", 200, 200, 200, 403, 200)]
    [InlineData("POST", "/equipes", 400, 400, 400, 403, 400)]
    [InlineData("GET", "/equipes/{equipe}", 200, 200, 403, 403, 404)]
    [InlineData("PUT", "/equipes/{equipe}", 400, 403, 403, 403, 404)]
    [InlineData("GET", "/equipes/{equipe}/membros", 200, 200, 403, 403, 404)]
    [InlineData("POST", "/equipes/{equipe}/membros", 400, 400, 403, 403, 404)]
    [InlineData("DELETE", "/equipes/{equipe}/membros/{diretor}", 409, 409, 403, 403, 404)]
    [InlineData("GET", "/equipes/{equipe}/documentos", 200, 200, 403, 200, 404)]
    [InlineData("POST", "/equipes/{equipe}/documentos", 400, 400, 403, 403, 404)]
    [InlineData("POST", "/equipes/{equipe}/documentos/{documento}/substituir", 400, 400, 403, 403, 404)]
    [InlineData("PATCH", "/equipes/{equipe}/documentos/{documento}/status", 400, 400, 403, 403, 404)]
    [InlineData("GET", "/equipes/{equipe}/documentos/{documento}/arquivo", 200, 200, 403, 200, 404)]
    [InlineData("GET", "/equipes/{equipe}/consultas", 200, 200, 403, 200, 404)]
    [InlineData("POST", "/equipes/{equipe}/consultas", 400, 400, 403, 400, 404)]
    [InlineData("GET", "/equipes/{equipe}/consultas/sugestoes", 200, 200, 403, 200, 404)]
    [InlineData("GET", "/equipes/{equipe}/consultas/trechos-citados", 200, 200, 403, 200, 404)]
    [InlineData("GET", "/equipes/{equipe}/consultas/{documento}", 404, 404, 403, 404, 404)]
    [InlineData("GET", "/equipes/{equipe}/decisoes", 200, 200, 403, 200, 404)]
    [InlineData("POST", "/equipes/{equipe}/decisoes", 403, 400, 403, 400, 404)]
    [InlineData("GET", "/equipes/{equipe}/decisoes/{decisao}", 200, 200, 403, 200, 404)]
    [InlineData("POST", "/equipes/{equipe}/decisoes/{decisao}/aprovar", 403, 200, 403, 403, 404)]
    [InlineData("POST", "/equipes/{equipe}/decisoes/{decisao}/rejeitar", 403, 400, 403, 403, 404)]
    [InlineData("GET", "/equipes/{equipe}/acoes", 200, 200, 403, 200, 404)]
    [InlineData("POST", "/equipes/{equipe}/acoes", 403, 400, 403, 403, 404)]
    [InlineData("PATCH", "/equipes/{equipe}/acoes/{acao}/status", 403, 400, 403, 400, 404)]
    [InlineData("GET", "/equipes/{equipe}/painel", 403, 200, 403, 403, 404)]
    [InlineData("GET", "/equipes/{equipe}/relatorios", 200, 200, 403, 403, 404)]
    [InlineData("POST", "/equipes/{equipe}/relatorios", 403, 400, 403, 403, 404)]
    [InlineData("GET", "/equipes/{equipe}/relatorios/{relatorio}", 200, 200, 403, 403, 404)]
    [InlineData("GET", "/acoes/minhas", 200, 200, 200, 200, 200)]
    [InlineData("GET", "/empresa/painel", 200, 403, 403, 403, 200)]
    [InlineData("GET", "/usuarios", 200, 403, 403, 403, 200)]
    [InlineData("GET", "/usuarios/opcoes", 200, 200, 200, 403, 200)]
    [InlineData("POST", "/usuarios", 400, 400, 400, 403, 400)]
    [InlineData("PATCH", "/usuarios/{colega}/status", 400, 403, 403, 403, 404)]
    [InlineData("PATCH", "/usuarios/{colega}/senha", 400, 400, 403, 403, 404)]
    public async Task Cada_rota_atende_so_quem_pode(
        string metodo,
        string caminho,
        int admin,
        int diretor,
        int diretorDeOutra,
        int colaborador,
        int adminDeFora)
    {
        var elenco = await CriarElencoAsync();
        var endereco = "/api" + caminho
            .Replace("{equipe}", $"{elenco.Equipe}", StringComparison.Ordinal)
            .Replace("{diretor}", $"{elenco.DiretorId}", StringComparison.Ordinal)
            .Replace("{documento}", $"{elenco.DocumentoId}", StringComparison.Ordinal)
            .Replace("{decisao}", $"{elenco.DecisaoId}", StringComparison.Ordinal)
            .Replace("{acao}", $"{elenco.AcaoId}", StringComparison.Ordinal)
            .Replace("{relatorio}", $"{elenco.RelatorioId}", StringComparison.Ordinal)
            .Replace("{colega}", $"{elenco.ColegaId}", StringComparison.Ordinal);

        Assert.Equal(
            [401, 403, admin, diretor, diretorDeOutra, colaborador, adminDeFora],
            [
                await PedirAsync(null),
                await PedirAsync(elenco.SuperAdmin),
                await PedirAsync(elenco.Admin),
                await PedirAsync(elenco.Diretor),
                await PedirAsync(elenco.DiretorDeOutra),
                await PedirAsync(elenco.Colaborador),
                await PedirAsync(elenco.AdminDeFora),
            ]);

        async Task<int> PedirAsync(string? token) => (int)(await api.EnviarAsync(
            new HttpMethod(metodo), endereco, token: token)).StatusCode;
    }

    /// <summary>
    /// Percorre todas as rotas registradas. A exceção é pelo endereço, e não pela política: uma rota nova
    /// que o SuperAdmin alcance reprova aqui, mesmo que a política dela o deixe entrar.
    /// </summary>
    [Fact]
    public async Task O_SuperAdmin_nao_alcanca_nenhuma_rota_de_empresa()
    {
        var elenco = await CriarElencoAsync();
        string[] foraDaEmpresa =
        [
            "GET /api/me",
            "GET /api/plataforma/empresas",
            "PATCH /api/plataforma/empresas/{id:guid}/status",
        ];
        var rotas = api.Api.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Cast<RouteEndpoint>()
            .Where(r => !r.RoutePattern.RawText!.StartsWith(
                RotasDeTeste.Prefixo, StringComparison.Ordinal))
            .Where(r => r.Metadata.GetMetadata<IAllowAnonymous>() is null)
            .ToLookup(r => foraDaEmpresa.Contains($"{Metodo(r)} {r.RoutePattern.RawText!.TrimEnd('/')}"));

        Assert.Equal(foraDaEmpresa.Length, rotas[true].Count());
        Assert.True(rotas[false].Count() >= 36);
        foreach (var rota in rotas[false])
        {
            // Um id que existe, para um 404 não se passar por recusa.
            var endereco = string.Join('/', rota.RoutePattern.PathSegments.Select(
                s => s.Parts is [RoutePatternParameterPart] ? $"{elenco.Equipe}"
                    : ((RoutePatternLiteralPart)s.Parts[0]).Content));
            var metodo = Metodo(rota);

            var resposta = await api.EnviarAsync(
                new HttpMethod(metodo), $"/{endereco}", token: elenco.SuperAdmin);

            Assert.True(
                resposta.StatusCode == HttpStatusCode.Forbidden,
                $"{metodo} {endereco} deu {resposta.StatusCode}.");
            await resposta.ConferirRecusaAsync(HttpStatusCode.Forbidden, "Sem permissão", SemPermissao);
        }

        static string Metodo(RouteEndpoint rota) =>
            rota.Metadata.GetRequiredMetadata<IHttpMethodMetadata>().HttpMethods[0];
    }

    [Fact]
    public async Task Id_fora_do_formato_e_equipe_que_nao_existe_dao_404_com_mensagens_proprias()
    {
        var elenco = await CriarElencoAsync();

        await (await api.LerAsync("/api/equipes/compras", elenco.Admin)).ConferirRecusaAsync(
            HttpStatusCode.NotFound, "Não encontrado", "Este endereço não existe.");
        await (await api.LerAsync($"/api/equipes/{Guid.NewGuid()}", elenco.Admin))
            .ConferirRecusaAsync(HttpStatusCode.NotFound, "Não encontrado", EquipeNaoExiste);
        await (await api.EnviarAsync(
                HttpMethod.Put, $"/api/equipes/{elenco.Equipe}", token: elenco.AdminDeFora))
            .ConferirRecusaAsync(HttpStatusCode.NotFound, "Não encontrado", EquipeNaoExiste);
    }

    private async Task<Elenco> CriarElencoAsync()
    {
        var empresa = await api.CriarEmpresaAsync();
        var diretor = await empresa.PessoaAsync("Diretor");
        var outro = await empresa.PessoaAsync("Diretor de outra");
        var colaborador = await empresa.PessoaAsync("Colaborador");
        var colega = await empresa.PessoaAsync("Colega");
        var equipe = await empresa.EquipeAsync(
            "Compras",
            (diretor, PapelEquipe.Diretor),
            (colaborador, PapelEquipe.Colaborador),
            (colega, PapelEquipe.Colaborador));
        await empresa.EquipeAsync("Jurídico", (outro, PapelEquipe.Diretor));
        var documento = await empresa.DocumentoAsync(equipe, diretor);
        // Ambas do Colaborador: assim, o Diretor pode avaliar a decisão, e os dois podem mudar a ação.
        var decisao = Exemplos.Decisao(equipe, colaborador.Id);
        var acao = Exemplos.Acao(equipe, colaborador.Id, diretor.Id);
        var relatorio = Exemplos.Relatorio(equipe, diretor.Id);
        await api.Banco.GravarComEmpresaAsync(empresa.Id, decisao, acao, relatorio);
        return new Elenco(
            equipe,
            documento.Id,
            decisao.Id,
            acao.Id,
            relatorio.Id,
            diretor.Id,
            colega.Id,
            await TokenAsync(await api.CriarPessoaAsync(PapelSistema.SuperAdmin)),
            await TokenAsync(empresa.Admin),
            await TokenAsync(diretor),
            await TokenAsync(outro),
            await TokenAsync(colaborador),
            await TokenAsync((await api.CriarEmpresaAsync()).Admin));

        async Task<string> TokenAsync(Usuario pessoa) => (await api.AbrirSessaoAsync(pessoa)).Token;
    }

    private sealed record Elenco(
        Guid Equipe,
        Guid DocumentoId,
        Guid DecisaoId,
        Guid AcaoId,
        Guid RelatorioId,
        Guid DiretorId,
        Guid ColegaId,
        string SuperAdmin,
        string Admin,
        string Diretor,
        string DiretorDeOutra,
        string Colaborador,
        string AdminDeFora);
}
