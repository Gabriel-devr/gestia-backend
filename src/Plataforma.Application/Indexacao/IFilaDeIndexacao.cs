namespace Plataforma.Application.Indexacao;

/// <summary>Direito de indexar um documento até certa hora. Vencido, outro pode pegá-lo.</summary>
/// <param name="tentativa">Já conta esta.</param>
public sealed class Reserva(
    Guid documentoId,
    Guid organizacaoId,
    DateTimeOffset enviadoEm,
    DateTimeOffset ate,
    short tentativa)
{
    public static readonly TimeSpan Duracao = TimeSpan.FromMinutes(10);

    public Guid DocumentoId { get; } = documentoId;

    public Guid OrganizacaoId { get; } = organizacaoId;

    public DateTimeOffset EnviadoEm { get; } = enviadoEm;

    /// <summary>Igual ao que está no banco: é por este valor que se sabe de quem é a reserva.</summary>
    public DateTimeOffset Ate { get; private set; } = ate;

    public short Tentativa { get; } = tentativa;

    public void Renovar(DateTimeOffset ate) => Ate = ate;
}

/// <summary>A fila é a própria tabela de documentos.</summary>
/// <remarks>
/// Os métodos que recebem uma <see cref="Reserva"/> só mudam o documento se ela ainda valer, e devolvem
/// falso se outro já o pegou. Eles precisam da empresa do documento definida no escopo.
/// </remarks>
public interface IFilaDeIndexacao
{
    /// <summary>
    /// Marca como erro quem gastou todas as tentativas e ficou sem ninguém para registrar a falha, porque
    /// o processo caiu. Olha todas as empresas e devolve quantos eram.
    /// </summary>
    Task<int> EncerrarEsgotadosAsync(CancellationToken cancelamento);

    /// <summary>Reserva o próximo documento de qualquer empresa e já conta a tentativa.</summary>
    Task<Reserva?> PegarAsync(CancellationToken cancelamento);

    Task<bool> RenovarAsync(Reserva reserva, CancellationToken cancelamento);

    /// <summary>Marca como indexado. Quem chama grava o conteúdo na mesma transação.</summary>
    Task<bool> ConcluirAsync(Reserva reserva, int totalPaginas, CancellationToken cancelamento);

    /// <param name="contarTentativa">Falso quando a culpa não é do documento.</param>
    Task<bool> DevolverAsync(
        Reserva reserva, TimeSpan espera, bool contarTentativa, CancellationToken cancelamento);

    Task<bool> RecusarAsync(Reserva reserva, string motivo, CancellationToken cancelamento);
}
