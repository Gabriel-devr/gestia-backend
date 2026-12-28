namespace Plataforma.Application.Banco;

public static class Filtros
{
    /// <summary>
    /// Limita a leitura à empresa do escopo. Só se desliga em consultas que rodam antes de haver
    /// empresa ou que precisam olhar todas, como o login.
    /// </summary>
    public const string Organizacao = "Organizacao";
}
