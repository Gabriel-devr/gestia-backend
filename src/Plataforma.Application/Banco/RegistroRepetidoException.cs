using Microsoft.EntityFrameworkCore;

namespace Plataforma.Application.Banco;

/// <summary>O banco recusou a gravação porque um índice único já tinha o valor.</summary>
public sealed class RegistroRepetidoException(string? indice, Exception causa)
    : DbUpdateException("Um índice único recusou a gravação.", causa)
{
    public string? Indice { get; } = indice;
}
