using System.Security.Cryptography;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Organizacoes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Tests.Apoio;

/// <summary>Entidades válidas, sem repetir o que é único, para os testes de uma classe não colidirem.</summary>
public static class Exemplos
{
    /// <summary>Sem fração de segundo: o banco guarda microssegundos, e o .NET, menos que isso.</summary>
    public static readonly DateTimeOffset Agora = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

    public static Organizacao Empresa(string? cnpj = null) =>
        new("Empresa", cnpj ?? RandomNumberGenerator.GetString("0123456789", Cnpj.Tamanho), Agora);

    public static Usuario Pessoa(Organizacao empresa, string? email = null)
    {
        var pessoa = new Usuario(
            empresa.Id, "Pessoa", email ?? EmailNovo(), PapelSistema.Usuario, Agora);
        pessoa.DefinirSenha("hash");
        return pessoa;
    }

    public static Usuario SuperAdmin()
    {
        var pessoa = new Usuario(null, "Super", EmailNovo(), PapelSistema.SuperAdmin, Agora);
        pessoa.DefinirSenha("hash");
        return pessoa;
    }

    public static Equipe Equipe(Organizacao empresa, string nome = "Equipe") =>
        new(empresa.Id, nome, null, Agora);

    public static string HashNovo() => RandomNumberGenerator.GetHexString(64, lowercase: true);

    private static string EmailNovo() => $"{Guid.NewGuid():N}@exemplo.com";
}
