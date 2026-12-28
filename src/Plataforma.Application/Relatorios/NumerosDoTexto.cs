using System.Collections.Frozen;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Plataforma.Application.Relatorios;

/// <summary>
/// Os números de um texto, escritos com algarismos ou por extenso, para comparar o que o modelo escreveu com
/// o que ele recebeu.
/// </summary>
/// <param name="Valores">Cada número, sem o jeito de escrever: "R$ 50 mil" e "50.000,00" são "50000".</param>
/// <param name="Contagens">
/// Quantas decisões, ações ou documentos o texto diz que há, pela situação ou no total: "3 aprovada" ou
/// "6 decisão". Uma contagem que não dá para entender vem com "?", e não é igual a nenhuma outra.
/// </param>
/// <remarks>
/// A frase que conta só é entendida se tiver um número e nenhuma palavra fora do vocabulário daqui. Assim,
/// uma situação desconhecida não se passa por outra. Percentual, dinheiro, data e ano não contam itens. "Um"
/// e "uma" costumam ser artigos, e ordinais e expressões vagas, como "a maioria", não são números.
/// </remarks>
public sealed partial record NumerosDoTexto(
    IReadOnlySet<string> Valores, IReadOnlySet<string> Contagens)
{
    private const int Dezena = 2;
    private const int Centena = 3;
    private const int Nenhuma = 4;

    private static readonly FrozenDictionary<string, int> PorExtenso = new Dictionary<string, int>
    {
        ["zero"] = 0,
        ["dois"] = 2,
        ["duas"] = 2,
        ["três"] = 3,
        ["tres"] = 3,
        ["quatro"] = 4,
        ["cinco"] = 5,
        ["seis"] = 6,
        ["sete"] = 7,
        ["oito"] = 8,
        ["nove"] = 9,
        ["dez"] = 10,
        ["onze"] = 11,
        ["doze"] = 12,
        ["treze"] = 13,
        ["catorze"] = 14,
        ["quatorze"] = 14,
        ["quinze"] = 15,
        ["dezesseis"] = 16,
        ["dezessete"] = 17,
        ["dezoito"] = 18,
        ["dezenove"] = 19,
        ["vinte"] = 20,
        ["trinta"] = 30,
        ["quarenta"] = 40,
        ["cinquenta"] = 50,
        ["sessenta"] = 60,
        ["setenta"] = 70,
        ["oitenta"] = 80,
        ["noventa"] = 90,
        ["cem"] = 100,
        ["cento"] = 100,
        ["duzentos"] = 200,
        ["duzentas"] = 200,
        ["trezentos"] = 300,
        ["trezentas"] = 300,
        ["quatrocentos"] = 400,
        ["quatrocentas"] = 400,
        ["quinhentos"] = 500,
        ["quinhentas"] = 500,
        ["seiscentos"] = 600,
        ["seiscentas"] = 600,
        ["setecentos"] = 700,
        ["setecentas"] = 700,
        ["oitocentos"] = 800,
        ["oitocentas"] = 800,
        ["novecentos"] = 900,
        ["novecentas"] = 900,
    }.ToFrozenDictionary();

    private static readonly FrozenDictionary<string, decimal> Multiplos = new Dictionary<string, decimal>
    {
        ["mil"] = 1_000,
        ["milhão"] = 1_000_000,
        ["milhões"] = 1_000_000,
        ["bilhão"] = 1_000_000_000,
        ["bilhões"] = 1_000_000_000,
    }.ToFrozenDictionary();

    /// <summary>Quantidades que não são um número, mas precisam estar no que foi enviado.</summary>
    private static readonly FrozenSet<string> Quantidades = new[]
    {
        "metade", "dobro", "triplo", "dúzia", "dúzias", "dezena", "dezenas", "centena", "centenas", "milhar",
        "milhares",
    }.ToFrozenSet();

    private static readonly FrozenDictionary<string, string> OQueConta = new Dictionary<string, string>
    {
        ["decisão"] = "decisão",
        ["decisões"] = "decisão",
        ["proposta"] = "decisão",
        ["propostas"] = "decisão",
        ["ação"] = "ação",
        ["ações"] = "ação",
        ["tarefa"] = "ação",
        ["tarefas"] = "ação",
        ["documento"] = "documento",
        ["documentos"] = "documento",
        ["arquivo"] = "documento",
        ["arquivos"] = "documento",
    }.ToFrozenDictionary();

    /// <summary>De quem é cada situação. Uma ação "aprovada" não existe.</summary>
    private static readonly FrozenDictionary<string, string> DeQuemE = new Dictionary<string, string>
    {
        ["aprovada"] = "decisão",
        ["rejeitada"] = "decisão",
        ["aguardando"] = "decisão",
        ["concluída"] = "ação",
        ["em andamento"] = "ação",
        ["cancelada"] = "ação",
        ["atrasada"] = "ação",
        ["com falha"] = "documento",
    }.ToFrozenDictionary();

    private static readonly FrozenDictionary<string, string> Situacoes =
        new (string Situacao, string Palavras)[]
        {
            ("aprovada", "aprovada aprovadas aprovado aprovados aprovou aprovaram aprovações"),
            ("rejeitada", "rejeitada rejeitadas rejeitou rejeitaram recusada recusadas recusou recusaram "
                + "reprovada reprovadas negada negadas rejeições recusas"),
            ("aguardando", "aguarda aguardam aguardando pendente pendentes esperam esperando pendências"),
            ("concluída", "concluída concluídas concluído concluídos concluiu concluíram finalizada "
                + "finalizadas finalizou finalizaram encerrada encerradas terminada terminadas terminou terminaram conclusões"),
            ("em andamento", "andamento"),
            ("cancelada", "cancelada canceladas cancelou cancelaram cancelamentos"),
            ("atrasada", "atrasada atrasadas atraso atrasos atrasou atrasaram vencida vencidas venceu venceram passou "
                + "passaram"),
            ("com falha", "falha falhas falhou falharam erro erros"),
        }
        .SelectMany(s => s.Palavras.Split(' ').Select(p => (Palavra: p, s.Situacao)))
        .ToFrozenDictionary(s => s.Palavra, s => s.Situacao);

    private static readonly FrozenSet<string> Verbos = Palavras(
        "foi foram está estão ficou ficaram continua continuam segue seguem é são");

    /// <summary>O resto do que uma frase que conta itens pode ter.</summary>
    private static readonly FrozenSet<string> Neutras = Palavras(
        "a as o os e à equipe no na do da de das dos em com ao todo total período prazo avaliação indexação "
        + "propôs criou enviou recebeu criada criadas enviado enviados nova novas novos já ainda há houve só "
        + "apenas somente delas deles");

    /// <summary>O número que vem depois é o nome de um deles, e não uma quantidade.</summary>
    private static readonly FrozenSet<string> Numerados = Palavras(
        "lote cláusula seção item artigo anexo capítulo página fase etapa obra número nº");

    private static readonly FrozenSet<string> Avaliou = Palavras(
        "aprovou aprovaram rejeitou rejeitaram recusou recusaram concluiu concluíram cancelou cancelaram");

    /// <summary>Depois delas, o substantivo já não é o que o número conta.</summary>
    private static readonly FrozenSet<string> Preposicoes = Palavras(
        "a à ao as às o os e de da do em no na nos nas por para com sem sobre entre que cada");

    public static NumerosDoTexto Ler(string texto)
    {
        // Com os asteriscos do negrito no meio, "9**7**" pareceria outros dois números.
        var limpo = Destaques().Replace(texto, "").Normalize(NormalizationForm.FormKC).ToLowerInvariant();
        var partes = Parte().Matches(limpo).Select(m => m.Value).ToList();
        var (valores, contagens) = (new HashSet<string>(), new HashSet<string>());
        var frase = new List<Pedaco>();
        for (var i = 0; i < partes.Count; i++)
        {
            var parte = partes[i];
            if (parte is "." or ";" or "!" or "?")
            {
                Contar(frase, contagens);
                frase.Clear();
            }
            else if (parte is "um" or "uma" or "nenhum" or "nenhuma" && !Multiplos.ContainsKey(Em(i + 1)))
            {
                frase.Add(new(parte, parte[0] == 'u' ? "1" : "0"));
            }
            else if (Quantidades.Contains(parte))
            {
                valores.Add(parte);
                frase.Add(new(parte, parte));
            }
            else if (LerNumero(i) is (var valor, var proxima))
            {
                valores.Add(valor);
                var ehData = Em(proxima) == "/" || (i > 0 && partes[i - 1] is "/" or "dia");
                frase.Add(new(parte, valor, ehData));
                i = proxima - 1;
            }
            else
            {
                frase.Add(new(parte));
            }
        }

        Contar(frase, contagens);
        return new(valores, contagens);

        string Em(int posicao) => posicao < partes.Count ? partes[posicao] : "";

        (string Valor, int Proxima)? LerNumero(int i)
        {
            if ((char.IsNumber(partes[i][0]) ? LerAlgarismos(i) : LerExtenso(i)) is not (var valor, var proxima))
            {
                return null;
            }

            return Em(proxima) == "%" ? (valor + "%", proxima + 1)
                : Em(proxima) == "por" && Em(proxima + 1) == "cento" ? (valor + "%", proxima + 2)
                : (valor, proxima);
        }

        (string Valor, int Proxima)? LerAlgarismos(int i) =>
            Decimal(partes[i]) is not { } numero ? (partes[i], i + 1)
                : Multiplos.TryGetValue(Em(i + 1), out var vezes) ? (Escrever(numero * vezes), i + 2)
                : (Escrever(numero), i + 1);

        (string Valor, int Proxima)? LerExtenso(int i)
        {
            decimal total = 0;
            int? parcial = null;
            var (ordem, inicio) = (Nenhuma, i);
            while (true)
            {
                // "Vinte e três" é um número. "Dois e três" são dois.
                var depoisDoE = i > inicio && Em(i) == "e";
                var palavra = Em(depoisDoE ? i + 1 : i);
                var algarismo = palavra is "um" or "uma" ? 1
                    : PorExtenso.TryGetValue(palavra, out var n) ? n : (int?)null;
                if (algarismo is { } lido && Ordem(lido) < ordem && (depoisDoE || parcial is null))
                {
                    (parcial, ordem) = ((parcial ?? 0) + lido, Ordem(lido));
                }
                else if (!depoisDoE && Multiplos.TryGetValue(palavra, out var vezes)
                    && (parcial is not null || (palavra == "mil" && i == inicio)))
                {
                    total += (parcial ?? 1) * vezes;
                    (parcial, ordem) = (null, Nenhuma);
                }
                else
                {
                    return i == inicio ? null : (Escrever(total + (parcial ?? 0)), i);
                }

                i += depoisDoE ? 2 : 1;
            }
        }

    }

    private static void Contar(List<Pedaco> frase, HashSet<string> contagens)
    {
        for (var i = 0; i < frase.Count; i++)
        {
            if (ContaItens(frase, i))
            {
                contagens.Add($"{frase[i].Valor} {Entender(frase) ?? "?"}");
            }
        }
    }

    /// <summary>Se o número é uma quantidade de decisões, ações ou documentos. Na dúvida, é.</summary>
    private static bool ContaItens(List<Pedaco> frase, int i)
    {
        var (texto, valor, ehData) = frase[i];
        if (valor is null)
        {
            return false;
        }

        var (antes, depois) = (Em(i - 1), Em(i + 1));
        if (valor.EndsWith('%'))
        {
            return depois is "das" or "dos" && OQueConta.ContainsKey(Em(i + 2));
        }

        // "Três das decisões" e "três novas decisões", mas não "três cotações por decisão".
        var temSubstantivo = frase.Skip(depois is "das" or "dos" ? i + 2 : i + 1).Take(3)
            .TakeWhile(p => char.IsLetter(p.Texto[0]) && !Preposicoes.Contains(p.Texto))
            .Any(p => OQueConta.ContainsKey(p.Texto));
        var temSituacao = Verbos.Contains(depois) || Situacoes.ContainsKey(depois) || depois is "delas" or "deles"
            || (depois is "já" or "ainda" or "em" or "com"
                && (Verbos.Contains(Em(i + 2)) || Situacoes.ContainsKey(Em(i + 2))));
        // "Aguarda três cotações" fala do que a decisão espera.
        var vemDaSituacao = Situacoes.TryGetValue(antes, out var situacao)
            && situacao != "aguardando" && antes is not ("passou" or "passaram");
        if (texto is "um" or "uma")
        {
            return temSituacao
                || (temSubstantivo && (vemDaSituacao || antes is "só" or "apenas" or "somente"));
        }

        if (temSubstantivo)
        {
            return true;
        }

        // Em "aprovou três cotações", o que se conta são as cotações.
        if (Avaliou.Contains(antes) && depois.Length > 0 && char.IsLetter(depois[0])
            && !Preposicoes.Contains(depois))
        {
            return false;
        }

        // Uma equipe não cria mil itens em um período: é um ano ou um valor.
        if (ehData || Numerados.Contains(antes) || antes == "r$" || !(valor.All(char.IsAsciiDigit) && valor.Length < 4 || Quantidades.Contains(valor)))
        {
            return false;
        }

        // Em "aprovadas: 3" e "concluídas, ao todo, duas", o número fecha o que veio antes.
        var fecha = depois.Length == 0 || !char.IsLetterOrDigit(depois[0]);
        var anterior = frase.Take(i).LastOrDefault(
            p => char.IsLetterOrDigit(p.Texto[0]) && !Neutras.Contains(p.Texto)).Texto ?? "";
        return temSituacao || vemDaSituacao || Participio().IsMatch(depois)
            || (fecha && (Situacoes.ContainsKey(anterior) || OQueConta.ContainsKey(anterior)
                || Verbos.Contains(anterior)));

        string Em(int posicao) => posicao >= 0 && posicao < frase.Count ? frase[posicao].Texto : "";
    }

    /// <summary>A situação contada ou, sem nenhuma, o que é contado. Nulo se a frase diz mais que isso.</summary>
    private static string? Entender(List<Pedaco> frase)
    {
        var palavras = frase.Where(p => p.Valor is null && char.IsLetter(p.Texto[0])).Select(p => p.Texto).ToList();
        var itens = palavras.Where(OQueConta.ContainsKey).Select(p => OQueConta[p]).Distinct().ToList();
        var situacoes = palavras.Where(Situacoes.ContainsKey).Select(p => Situacoes[p]).Distinct().ToList();
        if (frase.Count(p => p.Valor is not null) > 1 || itens.Count > 1 || situacoes.Count > 1
            || !palavras.All(p => OQueConta.ContainsKey(p) || Situacoes.ContainsKey(p) || Verbos.Contains(p)
                || Neutras.Contains(p)))
        {
            return null;
        }

        return situacoes is [var situacao]
            ? itens is [var item] && item != DeQuemE[situacao] ? null : situacao
            : itens.SingleOrDefault();
    }

    private static FrozenSet<string> Palavras(string lista) => lista.Split(' ').ToFrozenSet();

    private static int Ordem(int numero) => numero < 10 ? 1 : numero < 100 ? Dezena : Centena;

    /// <summary>Nulo se não é um número em português, como o "4.3" de uma seção.</summary>
    private static decimal? Decimal(string algarismos) =>
        algarismos.Length <= 15 && EmPortugues().IsMatch(algarismos)
            ? decimal.Parse(
                algarismos.Replace(".", "", StringComparison.Ordinal).Replace(',', '.'),
                CultureInfo.InvariantCulture)
            : null;

    private static string Escrever(decimal numero) =>
        numero.ToString("0.###############", CultureInfo.InvariantCulture);

    /// <summary>"Recusadas", "finalizados": uma situação, mesmo que não esteja na lista.</summary>
    [GeneratedRegex("[aeiíou]d[ao]s$", RegexOptions.CultureInvariant)]
    private static partial Regex Participio();

    [GeneratedRegex(@"[*_`~]")]
    private static partial Regex Destaques();

    [GeneratedRegex(@"r\$|\p{N}(?:[\p{N}.,]*\p{N})?|\p{L}+|[^\s\p{L}\p{N}]", RegexOptions.CultureInvariant)]
    private static partial Regex Parte();

    /// <summary>Com três casas depois da vírgula, poderia ser um milhar em inglês.</summary>
    [GeneratedRegex(@"^(?:[0-9]+|[0-9]{1,3}(?:\.[0-9]{3})+)(?:,(?![0-9]{3}$)[0-9]+)?$", RegexOptions.CultureInvariant)]
    private static partial Regex EmPortugues();

    /// <param name="Valor">Nulo se não é um número.</param>
    private readonly record struct Pedaco(string Texto, string? Valor = null, bool EhData = false);
}
