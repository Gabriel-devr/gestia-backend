namespace Plataforma.Application.Relatorios;

public static class Contagem
{
    private static readonly string[] PorExtenso =
        ["", "uma", "duas", "três", "quatro", "cinco", "seis", "sete", "oito", "nove"];

    /// <summary>"duas ações", "uma ação", "nenhuma ação". Só no feminino.</summary>
    public static string Escrever(int total, string singular, string plural) => total switch
    {
        0 => $"nenhuma {singular}",
        1 => $"uma {singular}",
        < 10 => $"{PorExtenso[total]} {plural}",
        _ => $"{total} {plural}",
    };

    public static string ComMaiuscula(string texto) => char.ToUpperInvariant(texto[0]) + texto[1..];
}
