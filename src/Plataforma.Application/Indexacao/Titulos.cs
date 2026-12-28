using System.Text.RegularExpressions;
using Plataforma.Domain.Documentos;

namespace Plataforma.Application.Indexacao;

/// <summary>Reconhece títulos pelo texto e tira deles o nome da seção que a tela mostra.</summary>
public static partial class Titulos
{
    private const int MaiorTitulo = 15;

    /// <summary>
    /// Curto o bastante para ser um título. Só isso não prova que é: negrito, letra maior ou estilo é que
    /// decidem.
    /// </summary>
    public static bool Cabe(string texto) =>
        texto.Length <= TrechoDocumento.TamanhoSecao
        && !texto.EndsWith(',') && !texto.EndsWith(';')
        && texto.Any(char.IsLetter)
        && texto.Count(c => c == ' ') < MaiorTitulo;

    /// <summary>
    /// "4.3 Aditivos" e "Cláusula 2 Assinatura" são títulos mesmo sem formatação. "1. Envie o pedido" não:
    /// pode ser um item de lista.
    /// </summary>
    public static bool TemNumeroDeSecao(string texto) =>
        Cabe(texto) && (VariosNiveis().IsMatch(texto) || ComNome().IsMatch(texto));

    /// <summary>"4.3 Aditivos." vira "seção 4.3". Sem número, a seção é o próprio título.</summary>
    public static string Secao(string titulo)
    {
        if (ComNome().Match(titulo) is { Success: true } nome)
        {
            return $"{nome.Groups[1].Value.ToLowerInvariant()} {nome.Groups[2].Value}";
        }

        if (ComNumero().Match(titulo) is { Success: true } numero)
        {
            return $"seção {numero.Groups[1].Value}";
        }

        var texto = titulo.TrimEnd('.', ':', ' ');
        if (texto.Length <= TrechoDocumento.TamanhoSecao)
        {
            return texto;
        }

        // Sem parar entre as metades de um caractere: o banco recusa uma sozinha.
        var fim = TrechoDocumento.TamanhoSecao - 1;
        fim -= char.IsHighSurrogate(texto[fim - 1]) ? 1 : 0;
        return texto[..fim].TrimEnd() + "…";
    }

    [GeneratedRegex(@"^\d{1,3}(\.\d{1,3})+\.?\s+\p{Lu}", RegexOptions.CultureInvariant)]
    private static partial Regex VariosNiveis();

    [GeneratedRegex(@"^(\d{1,3}(?:\.\d{1,3})*)[.)]?\s+\p{L}", RegexOptions.CultureInvariant)]
    private static partial Regex ComNumero();

    [GeneratedRegex(
        @"^(cap[íi]tulo|se[çc][ãa]o|cl[áa]usula|anexo)\s+(\d{1,3}(?:\.\d{1,3})*|[IVXLC]{1,7})(?=$|[\s.:ªº–—-])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ComNome();
}
