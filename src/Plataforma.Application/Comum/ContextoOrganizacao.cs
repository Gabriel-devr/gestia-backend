namespace Plataforma.Application.Comum;

public sealed class ContextoOrganizacao : IContextoOrganizacao
{
    public Guid? OrganizacaoId { get; private set; }

    public void Definir(Guid organizacaoId)
    {
        if (OrganizacaoId is { } atual && atual != organizacaoId)
        {
            throw new InvalidOperationException("Este escopo já pertence a outra empresa.");
        }

        OrganizacaoId = organizacaoId;
    }
}
