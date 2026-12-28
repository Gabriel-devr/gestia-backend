namespace Plataforma.Application.Acesso;

public interface ISenhas
{
    string GerarHash(string senha);

    /// <summary>
    /// Sem hash, a resposta é falsa, mas depois do mesmo trabalho: o tempo não revela se a conta existe.
    /// </summary>
    bool Conferir(string? hash, string senha);
}
