using System.Linq.Expressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Documentos;
using Plataforma.Application.Indexacao;
using Plataforma.Domain.Documentos;
using Plataforma.Domain.Usuarios;
using Plataforma.Infrastructure.Banco;

namespace Plataforma.Infrastructure.Seed;

/// <summary>O banco não pode receber os dados de demonstração.</summary>
public sealed class SeedRecusadoException(string mensagem) : Exception(mensagem);

/// <summary>
/// Grava os dados de demonstração que ainda não existem. O que já está no banco não muda, nem as
/// datas nem as senhas.
/// </summary>
/// <param name="arquivos">Nulo para não enviar os arquivos dos documentos.</param>
/// <param name="vetores">
/// Nulo para gravar os documentos sem os blocos da busca. Rodar de novo com eles acrescenta os que faltam.
/// </param>
public sealed class Semeador(
    PlataformaDbContext banco, IRelogio relogio, string senha, IArmazenamento? arquivos,
    VetoresDoSeed? vetores)
{
    private const int EnviosJuntos = 6;

    /// <summary>Documentos com trechos que o assistente não vai achar, por falta do vetor.</summary>
    public int DocumentosSemBlocos { get; private set; }

    /// <summary>Devolve quantas linhas gravou.</summary>
    public async Task<int> ExecutarAsync(CancellationToken cancelamento)
    {
        var datas = new DatasDoSeed(relogio);
        var empresas = Empresas.Criar(datas).ToList();
        await RecusarOutrasEmpresasAsync([.. empresas.Select(e => e.Id)], cancelamento);

        await AcrescentarAsync(empresas, e => e.Id, cancelamento);
        var pessoas = await AcrescentarAsync(Pessoas.Criar(datas), u => u.Id, cancelamento);
        if (pessoas.Count > 0)
        {
            // A senha é a mesma para todas, então um hash só basta. Cada um é lento de propósito.
            var hash = new PasswordHasher<Usuario>().HashPassword(pessoas[0], senha);
            pessoas.ForEach(p => p.DefinirSenha(hash));
        }

        var equipes = Empresas.CriarEquipes(datas).ToList();
        await AcrescentarAsync(equipes, e => e.Id, cancelamento);
        await AcrescentarAsync(
            Pessoas.CriarVinculos(datas), m => new { m.EquipeId, m.UsuarioId }, cancelamento);
        var acervo = Acervo.Criar(equipes, datas).ToList();
        await AcrescentarAsync(acervo, d => d.Id, cancelamento);
        var trechos = Conversas.CriarTrechos(acervo);
        await AcrescentarAsync(trechos.Values.SelectMany(t => t), t => t.Id, cancelamento);
        await AcrescentarBlocosAsync(acervo, trechos, cancelamento);
        await AcrescentarAsync(Conversas.CriarSugestoes(acervo, datas), p => p.Id, cancelamento);
        await AcrescentarAsync(Conversas.CriarConsultas(datas), c => c.Id, cancelamento);
        var decisoes = Decisoes.Criar(trechos.Values.SelectMany(t => t), datas).ToList();
        var acoes = Decisoes.CriarAcoes(datas).ToList();
        await AcrescentarAsync(decisoes, d => d.Id, cancelamento);
        await AcrescentarAsync(acoes, a => a.Id, cancelamento);
        await AcrescentarAsync(
            Relatorios.Criar(decisoes, acoes, acervo, relogio, datas), r => r.Id, cancelamento);
        await GuardarArquivosAsync(acervo, trechos, cancelamento);

        // Um salvamento só: ou entra tudo, ou nada.
        return await banco.SaveChangesAsync(cancelamento);
    }

    /// <summary>Os textos da busca de cada documento, para gerar os vetores deles.</summary>
    internal static IEnumerable<(Documento Documento, BlocoMontado Bloco)> MontarBlocos(IRelogio relogio)
    {
        var datas = new DatasDoSeed(relogio);
        var acervo = Acervo.Criar(Empresas.CriarEquipes(datas), datas).ToList();
        return MontarBlocos(acervo, Conversas.CriarTrechos(acervo));
    }

    private static IEnumerable<(Documento Documento, BlocoMontado Bloco)> MontarBlocos(
        IEnumerable<Documento> acervo, IReadOnlyDictionary<Guid, List<TrechoDocumento>> trechos) =>
        acervo.Where(d => trechos.ContainsKey(d.Id))
            .SelectMany(d => MontadorDeBlocos.Montar(trechos[d.Id]).Select(b => (d, b)));

    private async Task AcrescentarBlocosAsync(
        List<Documento> acervo,
        IReadOnlyDictionary<Guid, List<TrechoDocumento>> trechos,
        CancellationToken cancelamento)
    {
        var prontos = await banco.BlocosBusca.IgnoreQueryFilters([Filtros.Organizacao])
            .Select(b => b.DocumentoId).Distinct().ToHashSetAsync(cancelamento);
        foreach (var documento in MontarBlocos(acervo, trechos)
            .Where(b => !prontos.Contains(b.Documento.Id))
            .GroupBy(b => b.Documento, b => (b.Bloco, Vetor: vetores?.Procurar(b.Documento, b.Bloco))))
        {
            // Com um bloco a menos, o assistente responderia com metade do documento.
            if (documento.Any(b => b.Vetor is null))
            {
                DocumentosSemBlocos++;
                continue;
            }

            banco.AddRange(documento.Select(b => new BlocoBusca(
                documento.Key, b.Bloco.OrdemInicial, b.Bloco.OrdemFinal, b.Bloco.Conteudo, b.Vetor!,
                b.Bloco.Tokens, documento.Key.CriadoEm)));
        }
    }

    /// <summary>
    /// Envia os que faltam, mesmo que o cadastro já exista, de um seed sem o armazenamento. Vão antes do
    /// cadastro, para o worker não procurar o do documento que espera a indexação antes da hora.
    /// </summary>
    private async Task GuardarArquivosAsync(
        List<Documento> acervo,
        IReadOnlyDictionary<Guid, List<TrechoDocumento>> trechos,
        CancellationToken cancelamento)
    {
        if (arquivos is null)
        {
            return;
        }

        var naFila = acervo.Single(d => d.StatusIndexacao == StatusIndexacao.Pendente);
        var jaIndexado = await banco.Documentos.IgnoreQueryFilters([Filtros.Organizacao]).AnyAsync(
            d => d.Id == naFila.Id && d.StatusIndexacao != StatusIndexacao.Pendente, cancelamento);
        await Parallel.ForEachAsync(
            acervo.Where(d => d != naFila || !jaIndexado),
            new ParallelOptions { MaxDegreeOfParallelism = EnviosJuntos, CancellationToken = cancelamento },
            async (documento, parar) =>
            {
                if (await arquivos.BaixarAsync(
                    documento.CaminhoStorage, Stream.Null, long.MaxValue, parar) != Download.NaoExiste)
                {
                    return;
                }

                using var conteudo = new MemoryStream(
                    ArquivosDoAcervo.Criar(documento, trechos.GetValueOrDefault(documento.Id) ?? []));
                await arquivos.EnviarAsync(documento.CaminhoStorage, documento.MimeType, conteudo, parar);
            });
    }

    /// <summary>Uma empresa cadastrada de verdade indica que este não é um banco de demonstração.</summary>
    private async Task RecusarOutrasEmpresasAsync(Guid[] doSeed, CancellationToken cancelamento)
    {
        if (await banco.Organizacoes.IgnoreQueryFilters([Filtros.Organizacao])
            .AnyAsync(o => !doSeed.Contains(o.Id), cancelamento))
        {
            throw new SeedRecusadoException(
                "O banco tem empresas que não são do seed. Nada foi gravado.");
        }
    }

    private async Task<List<T>> AcrescentarAsync<T, TChave>(
        IEnumerable<T> linhas, Expression<Func<T, TChave>> chave, CancellationToken cancelamento)
        where T : class
    {
        var existentes = await banco.Set<T>().IgnoreQueryFilters([Filtros.Organizacao])
            .Select(chave).ToHashSetAsync(cancelamento);
        var chaveDe = chave.Compile();
        var novas = linhas.Where(l => !existentes.Contains(chaveDe(l))).ToList();
        banco.AddRange(novas);
        return novas;
    }
}
