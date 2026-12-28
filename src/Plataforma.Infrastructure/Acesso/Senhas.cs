using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Plataforma.Application.Acesso;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Infrastructure.Acesso;

internal sealed class Senhas : ISenhas
{
    private readonly PasswordHasher<Usuario> _hasher;
    private readonly string _hashDeNinguem;

    public Senhas(IOptions<PasswordHasherOptions> opcoes)
    {
        _hasher = new PasswordHasher<Usuario>(opcoes);
        _hashDeNinguem = GerarHash("");
    }

    // O PasswordHasher não usa a pessoa, só a recebe.
    public string GerarHash(string senha) => _hasher.HashPassword(null!, senha);

    public bool Conferir(string? hash, string senha)
    {
        var resultado = _hasher.VerifyHashedPassword(null!, hash ?? _hashDeNinguem, senha);
        return hash is not null && resultado != PasswordVerificationResult.Failed;
    }
}
