using Plataforma.Application.Indexacao;

namespace Plataforma.Infrastructure.Indexacao;

/// <summary>Junta os parágrafos de um arquivo e interrompe a leitura no primeiro limite estourado.</summary>
public sealed class ColetorDeParagrafos(OpcoesIndexacao limites, CancellationToken prazo)
{
    private readonly List<Paragrafo> _paragrafos = [];
    private long _caracteres;

    public OpcoesIndexacao Limites { get; } = limites;

    public int TotalPaginas { get; set; } = 1;

    public TextoExtraido Texto => new(_paragrafos, Math.Max(1, TotalPaginas));

    /// <summary>Chame a cada página ou parágrafo: é o único ponto em que a leitura pode ser parada.</summary>
    public void ConferirTempo() => prazo.ThrowIfCancellationRequested();

    /// <summary>Conte antes de juntar o texto na memória, inclusive o que depois não for usado.</summary>
    public void Contar(int caracteres)
    {
        _caracteres += caracteres;
        if (_caracteres > Limites.Caracteres)
        {
            throw ArquivoRecusadoException.GrandeDemais();
        }
    }

    /// <summary>Nulo se não sobrou texto depois da limpeza.</summary>
    public Paragrafo? Acrescentar(int pagina, string texto)
    {
        ConferirTempo();
        var limpo = TextoLimpo.De(texto);
        if (limpo.Length == 0)
        {
            return null;
        }

        if (_paragrafos.Count == Limites.Paragrafos)
        {
            throw ArquivoRecusadoException.GrandeDemais();
        }

        var paragrafo = new Paragrafo(pagina, limpo);
        _paragrafos.Add(paragrafo);
        return paragrafo;
    }
}
