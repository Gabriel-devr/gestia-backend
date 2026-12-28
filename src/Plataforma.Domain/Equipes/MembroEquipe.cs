using Plataforma.Domain.Usuarios;

namespace Plataforma.Domain.Equipes;

/// <summary>Vínculo de uma pessoa com uma equipe. Sair não apaga a linha, e voltar a reabre.</summary>
public sealed class MembroEquipe
{
    public MembroEquipe(Guid equipeId, Guid usuarioId, PapelEquipe papel, DateTimeOffset entrouEm)
    {
        EquipeId = equipeId;
        UsuarioId = usuarioId;
        Papel = papel;
        EntrouEm = entrouEm;
    }

    private MembroEquipe()
    {
    }

    public Guid EquipeId { get; private set; }

    public Equipe Equipe { get; private set; } = null!;

    public Guid UsuarioId { get; private set; }

    public Usuario Usuario { get; private set; } = null!;

    public PapelEquipe Papel { get; private set; }

    public DateTimeOffset EntrouEm { get; private set; }

    /// <summary>Nulo enquanto o vínculo está aberto.</summary>
    public DateTimeOffset? SaiuEm { get; private set; }

    public void Encerrar(DateTimeOffset agora)
    {
        if (SaiuEm is not null)
        {
            throw new InvalidOperationException("O vínculo já foi encerrado.");
        }

        SaiuEm = agora;
    }

    public void Reabrir(PapelEquipe papel, DateTimeOffset agora)
    {
        if (SaiuEm is null)
        {
            throw new InvalidOperationException("O vínculo já está aberto.");
        }

        Papel = papel;
        EntrouEm = agora;
        SaiuEm = null;
    }
}
