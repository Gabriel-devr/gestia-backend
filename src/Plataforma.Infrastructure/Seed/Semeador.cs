using System.Linq.Expressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Domain.Usuarios;
using Plataforma.Infrastructure.Banco;

namespace Plataforma.Infrastructure.Seed;

/// <summary>O banco não pode receber os dados de demonstração.</summary>
public sealed class SeedRecusadoException(string mensagem) : Exception(mensagem);

/// <summary>
/// Grava os dados de demonstração que ainda não existem. O que já está no banco não muda, nem as
/// datas nem as senhas.
/// </summary>
public sealed class Semeador(PlataformaDbContext banco, IRelogio relogio, string senha)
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
        await AcrescentarAsync(Acervo.Criar(equipes, datas), d => d.Id, cancelamento);

        // Um salvamento só: ou entra tudo, ou nada.
        return await banco.SaveChangesAsync(cancelamento);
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
