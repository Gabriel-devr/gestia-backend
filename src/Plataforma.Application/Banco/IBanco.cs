using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Organizacoes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Application.Banco;

/// <summary>O banco visto pelos casos de uso, sempre limitado à empresa do escopo.</summary>
/// <remarks>A auditoria fica de fora: quem a grava é o próprio salvamento.</remarks>
public interface IBanco
{
    DbSet<Organizacao> Organizacoes { get; }

    DbSet<Usuario> Usuarios { get; }

    DbSet<TokenRedefinicaoSenha> TokensRedefinicaoSenha { get; }

    DbSet<RefreshToken> RefreshTokens { get; }

    DbSet<Equipe> Equipes { get; }

    DbSet<MembroEquipe> MembrosEquipe { get; }

    /// <summary>Para abrir transações.</summary>
    DatabaseFacade Database { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
