using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Plataforma.Domain.Documentos;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Assistente;

/// <summary>Uma equipe com um Diretor e um Colaborador, em uma empresa só do teste.</summary>
internal sealed record CenaDoAssistente(
    ApiComBanco Api, EmpresaDeTeste Empresa, Usuario Diretor, Usuario Colaborador, Guid Equipe, string Token)
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    public string Endereco => $"/api/equipes/{Equipe}/consultas";

    /// <param name="Token">Do Colaborador.</param>
    public static async Task<CenaDoAssistente> CriarAsync(ApiComBanco api)
    {
        var empresa = await api.CriarEmpresaAsync();
        var diretor = await empresa.PessoaAsync("Beatriz");
        var colaborador = await empresa.PessoaAsync("Rafael");
        var equipe = await empresa.EquipeAsync(
            "Compras", (diretor, PapelEquipe.Diretor), (colaborador, PapelEquipe.Colaborador));
        return new(
            api, empresa, diretor, colaborador, equipe, (await api.AbrirSessaoAsync(colaborador)).Token);
    }

    public static string Responder(string resposta, params int[] citados) =>
        JsonSerializer.Serialize(new { encontrou = true, resposta, citados });

    public Task<HttpResponseMessage> PerguntarAsync(
        string? pergunta = "Qual é o prazo?", string? token = null, CancellationToken? cancelamento = null) =>
        Api.EnviarAsync(
            HttpMethod.Post, Endereco, new { pergunta }, token: token ?? Token, cancelamento: cancelamento);

    public async Task<JsonElement> LerAsync(string caminho = "", string? token = null) =>
        await (await Api.LerAsync(Endereco + caminho, token ?? Token)).LerCorpoAsync();

    public async Task<int> ContarAsync()
    {
        await using var escopo = Api.Banco.Abrir(Empresa.Id);
        return await escopo.Banco.Consultas.CountAsync(c => c.EquipeId == Equipe, Cancelamento);
    }

    /// <summary>Documento vigente e indexado, na página 1, com um bloco só.</summary>
    /// <param name="textos">Um por trecho. O que começa com "#" é título.</param>
    /// <param name="vetor">Nulo para o da pergunta: distância zero.</param>
    public Task<Documento> IndexarAsync(
        string titulo, string[] textos, float[]? vetor = null, Guid? equipe = null,
        DateTimeOffset? em = null) => IndexarAsync(
            titulo, [.. textos.Select(t => (1, t))], vetor, equipe, em);

    public async Task<Documento> IndexarAsync(
        string titulo, (int Pagina, string Texto)[] textos, float[]? vetor = null, Guid? equipe = null,
        DateTimeOffset? em = null)
    {
        var enviado = await Empresa.DocumentoAsync(equipe ?? Equipe, Diretor, titulo, em);
        await Api.MudarComoAsync(Empresa.Id, async banco =>
        {
            var documento = await banco.Documentos.SingleAsync(d => d.Id == enviado.Id, Cancelamento);
            documento.ConcluirIndexacao(9, em ?? Exemplos.Agora);
            var trechos = textos.Select((t, i) => new TrechoDocumento(
                documento, i + 1, t.Pagina, "seção 1", t.Texto.TrimStart('#'), t.Texto[0] == '#',
                Exemplos.Agora)).ToList();
            banco.TrechosDocumento.AddRange(trechos);
            banco.BlocosBusca.Add(new BlocoBusca(
                documento, 1, trechos.Count, string.Join('\n', trechos.Select(t => t.Conteudo)),
                vetor ?? Exemplos.Vetor(0), 10, Exemplos.Agora));
        });
        return enviado;
    }

    public Task MudarAsync(Guid documentoId, Action<Documento> mudar) =>
        Api.MudarComoAsync(Empresa.Id, async banco =>
            mudar(await banco.Documentos.SingleAsync(d => d.Id == documentoId, Cancelamento)));
}
