using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Domain.Equipes;

namespace Plataforma.Application.Equipes;

/// <summary>
/// A equipe do endereço do pedido e o papel de quem pede nela. A autorização a carrega, sempre com o
/// filtro por empresa, e os casos de uso a recebem pronta.
/// </summary>
public sealed class EquipeAtual(IBanco banco, IUsuarioAtual atual)
{
    private Equipe? _equipe;

    /// <exception cref="InvalidOperationException">
    /// A rota não tem uma política de equipe, e ninguém conferiu a quem a equipe pertence.
    /// </exception>
    public Equipe Equipe => _equipe
        ?? throw new InvalidOperationException("A rota precisa de uma política de equipe.");

    /// <summary>Nulo para quem não participa, como o Admin.</summary>
    public PapelEquipe? Papel { get; private set; }

    /// <summary>Falso se a equipe não existe ou é de outra empresa.</summary>
    public async Task<bool> CarregarAsync(Guid equipeId, CancellationToken cancelamento)
    {
        var achada = await banco.Equipes.AsNoTracking()
            .Where(e => e.Id == equipeId)
            .Select(e => new
            {
                Equipe = e,
                Papel = banco.MembrosEquipe
                    .Where(m => m.EquipeId == e.Id && m.UsuarioId == atual.Id && m.SaiuEm == null)
                    .Select(m => (PapelEquipe?)m.Papel)
                    .SingleOrDefault(),
            })
            .SingleOrDefaultAsync(cancelamento);
        _equipe = achada?.Equipe;
        Papel = achada?.Papel;
        return achada is not null;
    }
}
