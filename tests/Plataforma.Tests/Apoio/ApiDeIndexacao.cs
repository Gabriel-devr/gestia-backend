using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Plataforma.Application.Comum;
using Plataforma.Application.Indexacao;
using Plataforma.Domain.Documentos;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Organizacoes;

namespace Plataforma.Tests.Apoio;

/// <summary>
/// A API com um banco só dela: a fila é uma para todas as empresas, e o ciclo pegaria documentos de outros
/// testes.
/// </summary>
public sealed class ApiDeIndexacao(ServidorDeTeste servidor)
    : ApiComBanco(BancoDeTeste.Exclusivo(servidor))
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    /// <summary>Esvazia a fila e devolve os serviços falsos ao comum. Chame antes de cada teste.</summary>
    public async Task ReiniciarAsync()
    {
        Api.Ia.Reiniciar();
        Api.Armazenamento.Arquivos.Clear();
        Api.Armazenamento.NoDownload = null;
        await using var escopo = Banco.Abrir();
        await escopo.Banco.Documentos.IgnoreQueryFilters().ExecuteDeleteAsync(Cancelamento);
    }

    /// <summary>Um worker, com a própria pausa. Dois deles são como duas instâncias da API.</summary>
    public CicloDeIndexacao NovoWorker() => new(
        Api.Services.GetRequiredService<IServiceScopeFactory>(),
        new PausaDaFila(),
        Api.Services.GetRequiredService<IRelogio>(),
        Api.Services.GetRequiredService<ILogger<CicloDeIndexacao>>());

    /// <summary>Documento novo na fila, com o arquivo guardado, em uma empresa só dele.</summary>
    /// <param name="conteudo">Nulo para um PDF curto que indexa sem erro.</param>
    /// <param name="idade">Há quanto tempo foi enviado.</param>
    public async Task<NaFila> EnfileirarAsync(
        byte[]? conteudo = null, FormatoDeArquivo? formato = null, TimeSpan idade = default)
    {
        formato ??= FormatoDeArquivo.Pdf;
        var empresa = Exemplos.Empresa();
        var autor = Exemplos.Pessoa(empresa);
        var equipe = Exemplos.Equipe(empresa);
        var documento = new Documento(
            equipe, "Norma de entrega", TipoDocumento.Norma,
            new("norma" + formato.Extensao, formato, 1_000, Exemplos.HashNovo()),
            autor.Id, Relogio.GetUtcNow() - idade);
        await Banco.GravarAsync(empresa, autor, equipe, documento);
        Api.Armazenamento.Arquivos[documento.CaminhoStorage] =
            (documento.MimeType, conteudo ?? PdfDeTeste.Curto());
        return new NaFila(this, empresa, equipe, documento.Id, documento.CaminhoStorage);
    }

    public sealed class NaFila(
        ApiDeIndexacao api, Organizacao empresa, Equipe equipe, Guid id, string caminho)
    {
        public Guid Id { get; } = id;

        public Guid EmpresaId { get; } = empresa.Id;

        public Guid EquipeId { get; } = equipe.Id;

        public string Caminho { get; } = caminho;

        public async Task<Documento> LerAsync()
        {
            await using var escopo = api.Banco.Abrir(EmpresaId);
            return await escopo.Banco.Documentos.AsNoTracking()
                .SingleAsync(d => d.Id == Id, Cancelamento);
        }

        /// <summary>Quantos trechos, blocos e perguntas o documento tem.</summary>
        public async Task<(int Trechos, int Blocos, int Perguntas)> ContarAsync()
        {
            await using var escopo = api.Banco.Abrir(EmpresaId);
            return (
                await escopo.Banco.TrechosDocumento.CountAsync(t => t.DocumentoId == Id, Cancelamento),
                await escopo.Banco.BlocosBusca.CountAsync(b => b.DocumentoId == Id, Cancelamento),
                await escopo.Banco.PerguntasSugeridas.CountAsync(p => p.DocumentoId == Id, Cancelamento));
        }

        /// <summary>Confere a situação na fila. A hora vale com uma folga, porque o relógio anda.</summary>
        /// <param name="em">Daqui a quanto tempo o documento pode ser pego.</param>
        public async Task ConferirAsync(
            StatusIndexacao status, int tentativas, TimeSpan? em = null, string? erro = null)
        {
            var documento = await LerAsync();
            Assert.Equal(
                (status, tentativas, erro),
                (documento.StatusIndexacao, documento.TentativasIndexacao, documento.ErroIndexacao));
            Assert.Equal(em is null, documento.IndexarAPartirDe is null);
            if (em is { } espera)
            {
                var falta = documento.IndexarAPartirDe!.Value - api.Relogio.GetUtcNow();
                Assert.InRange(falta, espera - TimeSpan.FromSeconds(30), espera);
            }
        }
    }
}
