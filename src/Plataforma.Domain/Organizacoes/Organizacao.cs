namespace Plataforma.Domain.Organizacoes;

public sealed class Organizacao
{
    public const int TamanhoNome = 200;

    public Organizacao(string nome, string cnpj, DateTimeOffset criadoEm, Guid? id = null)
    {
        Id = id ?? Guid.CreateVersion7();
        Nome = nome.Trim();
        Cnpj = Organizacoes.Cnpj.Normalizar(cnpj);
        Status = StatusOrganizacao.Ativa;
        CriadoEm = criadoEm;
    }

    private Organizacao()
    {
    }

    public Guid Id { get; private set; }

    public string Nome { get; private set; } = "";

    /// <summary>Só letras maiúsculas e números.</summary>
    public string Cnpj { get; private set; } = "";

    public StatusOrganizacao Status { get; private set; }

    public DateTimeOffset CriadoEm { get; private set; }

    public void AlterarStatus(StatusOrganizacao status) => Status = status;
}
