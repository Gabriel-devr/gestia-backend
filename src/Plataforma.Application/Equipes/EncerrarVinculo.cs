using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Domain.Equipes;

namespace Plataforma.Application.Equipes;

/// <summary>Tira a pessoa da equipe, desde que ainda sobre um diretor com a conta ativa.</summary>
public sealed class EncerrarVinculo(IBanco banco, EquipeAtual equipeAtual, IRelogio relogio)
{
    public async Task<Result> ExecutarAsync(Guid usuarioId, CancellationToken cancelamento)
    {
        var equipeId = equipeAtual.Equipe.Id;
        await using var transacao = await banco.Database.BeginTransactionAsync(cancelamento);
        // Duas saídas da mesma equipe entram em fila: juntas, cada uma contaria com o diretor da outra.
        await banco.TravarEquipeAsync(equipeId, cancelamento);

        var vinculo = await banco.VinculosAbertos().SingleOrDefaultAsync(
            m => m.EquipeId == equipeId && m.UsuarioId == usuarioId, cancelamento);
        if (vinculo is null)
        {
            return FalhasDeEquipe.VinculoNaoExiste;
        }

        if (vinculo.Papel == PapelEquipe.Diretor
            && !await banco.Direcoes().AnyAsync(
                d => d.EquipeId == equipeId && d.UsuarioId != usuarioId && d.Usuario.Ativo,
                cancelamento))
        {
            return FalhasDeEquipe.SemDiretor;
        }

        vinculo.Encerrar(relogio.Agora);
        await banco.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
        return Result.Ok;
    }
}
