using System.Linq.Expressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Documentos;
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
/// <param name="arquivos">Nulo para gravar só o cadastro dos documentos.</param>
public sealed class Semeador(
    PlataformaDbContext banco, IRelogio relogio, string senha, IArmazenamento? arquivos)
{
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
        await GuardarArquivoAsync(
            acervo.Single(d => d.StatusIndexacao == StatusIndexacao.Pendente), cancelamento);

        // Um salvamento só: ou entra tudo, ou nada.
        return await banco.SaveChangesAsync(cancelamento);
    }

    /// <summary>
    /// Só um documento da demonstração espera a indexação. O arquivo vai antes do cadastro, para o worker
    /// não procurá-lo antes da hora. Vai também se o cadastro já existe, de um seed sem o armazenamento.
    /// </summary>
    private async Task GuardarArquivoAsync(Documento documento, CancellationToken cancelamento)
    {
        if (arquivos is null
            || await banco.Documentos.IgnoreQueryFilters([Filtros.Organizacao]).AnyAsync(
                d => d.Id == documento.Id && d.StatusIndexacao != StatusIndexacao.Pendente, cancelamento)
            || await arquivos.BaixarAsync(
                documento.CaminhoStorage, Stream.Null, long.MaxValue, cancelamento) != Download.NaoExiste)
        {
            return;
        }

        using var conteudo = new MemoryStream(ArquivosDoAcervo.ManualDeAssinaturaDigital());
        await arquivos.EnviarAsync(
            documento.CaminhoStorage, documento.MimeType, conteudo, cancelamento);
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
