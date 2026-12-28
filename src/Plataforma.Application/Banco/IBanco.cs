using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Plataforma.Domain.Acoes;
using Plataforma.Domain.Consultas;
using Plataforma.Domain.Decisoes;
using Plataforma.Domain.Documentos;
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

    DbSet<Documento> Documentos { get; }

    DbSet<TrechoDocumento> TrechosDocumento { get; }

    DbSet<BlocoBusca> BlocosBusca { get; }

    DbSet<PerguntaSugerida> PerguntasSugeridas { get; }

    DbSet<Consulta> Consultas { get; }

    DbSet<CitacaoConsulta> CitacoesConsulta { get; }

    DbSet<Decisao> Decisoes { get; }

    DbSet<Acao> Acoes { get; }

    /// <summary>Para abrir transações.</summary>
    DatabaseFacade Database { get; }

    /// <exception cref="RegistroRepetidoException">Um índice único recusou a gravação.</exception>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Trava a conta até o fim da transação aberta. Quem encerra sessões pede a trava exclusiva, e quem
    /// abre ou renova, a compartilhada: assim, nenhuma sessão nasce no meio de um encerramento.
    /// </summary>
    Task TravarUsuarioAsync(Guid usuarioId, TravaDeUsuario trava, CancellationToken cancelamento);

    /// <summary>
    /// Trava a equipe até o fim da transação aberta. Quem depende da lista inteira de membros espera a
    /// vez, em vez de decidir com uma lista que outro pedido está mudando.
    /// </summary>
    Task TravarEquipeAsync(Guid equipeId, CancellationToken cancelamento);

    /// <summary>
    /// Trava os documentos da equipe que ainda servem às respostas, até o fim da transação aberta, e diz
    /// quantos são. Quem quiser revogar ou substituir um deles espera a vez.
    /// </summary>
    Task<int> TravarVigentesAsync(
        Guid equipeId, IReadOnlyCollection<Guid> documentoIds, CancellationToken cancelamento);
}

public enum TravaDeUsuario
{
    Compartilhada,
    Exclusiva,
}
