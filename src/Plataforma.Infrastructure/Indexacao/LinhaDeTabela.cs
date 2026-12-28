namespace Plataforma.Infrastructure.Indexacao;

internal static class LinhaDeTabela
{
    /// <summary>O máximo que uma célula acrescenta ao texto dela: o separador e o sinal de vazia.</summary>
    public const int Acrescimo = 4;

    /// <summary>A célula vazia ganha um sinal, para o valor seguinte não parecer da coluna dela.</summary>
    public static string Montar(IEnumerable<string> celulas) =>
        string.Join(" | ", celulas.Select(c => string.IsNullOrWhiteSpace(c) ? "-" : c.Trim()));
}
