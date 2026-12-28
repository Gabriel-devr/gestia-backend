using System.Collections.Immutable;
using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Domain.Organizacoes;

namespace Plataforma.Application.Acesso;

/// <summary>Diz se um token de acesso bem assinado ainda pode ser usado.</summary>
public sealed class SituacaoDaSessao(IBanco banco, CacheDeSessoes cache)
{
    /// <summary>
    /// Verdadeiro se a conta está ativa, a empresa não está suspensa e a sessão não foi encerrada.
    /// </summary>
    public async Task<bool> ValeAsync(
        Guid usuarioId, Guid? empresaId, Guid sessaoId, CancellationToken cancelamento)
    {
        ImmutableArray<Guid> ids = empresaId is { } empresa
            ? [usuarioId, empresa, sessaoId]
            : [usuarioId, sessaoId];
        if (ids.All(cache.Contem))
        {
            return true;
        }

        var versao = cache.Versao;
        var vale = await banco.RefreshTokens
            .IgnoreQueryFilters([Filtros.Organizacao])
            .AnyAsync(
                t => t.FamiliaId == sessaoId
                    && t.RevogadoEm == null
                    && t.UsuarioId == usuarioId
                    && t.Usuario.Ativo
                    && t.Usuario.OrganizacaoId == empresaId
                    && (t.Usuario.OrganizacaoId == null
                        || t.Usuario.Organizacao!.Status == StatusOrganizacao.Ativa),
                cancelamento);
        if (vale)
        {
            cache.Guardar(versao, ids);
        }

        return vale;
    }
}
