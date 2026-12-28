using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Plataforma.Application.Comum;
using Plataforma.Domain.Acoes;
using Plataforma.Domain.Decisoes;
using Plataforma.Domain.Documentos;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Relatorios;

/// <summary>Uma equipe com Diretora e Colaborador, em uma empresa só do teste.</summary>
/// <param name="Token">Da Diretora.</param>
internal sealed record CenaDeRelatorios(
    ApiComBanco Api, EmpresaDeTeste Empresa, Usuario Beatriz, Usuario Rafael, Guid Equipe, string Token)
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    public string Endereco => $"/api/equipes/{Equipe}/relatorios";

    public IRelogio Relogio => Api.Api.Services.GetRequiredService<IRelogio>();

    public static async Task<CenaDeRelatorios> CriarAsync(ApiComBanco api)
    {
        var empresa = await api.CriarEmpresaAsync();
        var beatriz = await empresa.PessoaAsync("Beatriz");
        var rafael = await empresa.PessoaAsync("Rafael");
        var equipe = await empresa.EquipeAsync(
            "Compras", (beatriz, PapelEquipe.Diretor), (rafael, PapelEquipe.Colaborador));
        return new(api, empresa, beatriz, rafael, equipe, (await api.AbrirSessaoAsync(beatriz)).Token);
    }

    public static string Responder(string decisoes = "", string acoes = "", string documentos = "") =>
        JsonSerializer.Serialize(new { decisoes, acoes, documentos });

    /// <summary>De ontem a hoje, se nada for dito.</summary>
    public Task<HttpResponseMessage> GerarAsync(
        DateOnly? inicio = null, DateOnly? fim = null, CancellationToken? cancelamento = null) =>
        Api.EnviarAsync(
            HttpMethod.Post,
            Endereco,
            new
            {
                periodoInicio = inicio ?? Relogio.Hoje.AddDays(-1),
                periodoFim = fim ?? Relogio.Hoje,
            },
            token: Token,
            cancelamento: cancelamento);

    public Task GravarAsync(params object[] entidades) =>
        Api.Banco.GravarComEmpresaAsync(Empresa.Id, entidades);

    /// <summary>Um documento antigo, fora do período, com um trecho por texto.</summary>
    public async Task<List<TrechoDocumento>> TrechosAsync(string titulo, params string[] textos)
    {
        var enviado = await Empresa.DocumentoAsync(
            Equipe, Beatriz, titulo, Relogio.Agora.AddDays(-100));
        var trechos = new List<TrechoDocumento>();
        await Api.MudarComoAsync(Empresa.Id, async banco =>
        {
            var documento = await banco.Documentos.SingleAsync(d => d.Id == enviado.Id, Cancelamento);
            documento.ConcluirIndexacao(9, Exemplos.Agora);
            trechos.AddRange(textos.Select((t, i) =>
                new TrechoDocumento(documento, i + 1, 1, "seção 1", t, false, Exemplos.Agora)));
            banco.TrechosDocumento.AddRange(trechos);
        });
        return trechos;
    }

    public Decisao Decisao(
        string titulo, DateTimeOffset? em = null, params IEnumerable<TrechoDocumento> fontes) =>
        Exemplos.Decisao(Equipe, Rafael.Id, titulo, em ?? Relogio.Agora, fontes);

    public Acao Acao(
        string titulo, int prazoEmDias = 5, StatusAcao status = StatusAcao.Aberta, DateTimeOffset? em = null)
    {
        var criada = em ?? Relogio.Agora;
        var acao = new Acao(
            Equipe, null, titulo, null, Rafael.Id, Beatriz.Id, Relogio.Hoje.AddDays(prazoEmDias), criada);
        acao.MudarStatus(status, criada);
        return acao;
    }

    public async Task<int> ContarAsync()
    {
        await using var escopo = Api.Banco.Abrir(Empresa.Id);
        return await escopo.Banco.Relatorios.CountAsync(r => r.EquipeId == Equipe, Cancelamento);
    }
}
