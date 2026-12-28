using System.IO.Compression;
using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Plataforma.Application.Documentos;
using Plataforma.Application.Indexacao;
using Plataforma.Domain.Documentos;

namespace Plataforma.Infrastructure.Indexacao;

/// <summary>Lê o corpo do documento em fluxo, sem montar a árvore dele na memória.</summary>
internal sealed class LeitorDeDocx : ILeitorDeArquivo
{
    /// <summary>
    /// Maior tag, ou texto entre duas tags. O leitor guarda cada um inteiro, e uma tag com 1 MB de
    /// atributos já ocupa dezenas.
    /// </summary>
    private const int MaiorPedacoDeXml = 1024 * 1024;

    /// <summary>Estilos ficam na memória durante a leitura. Um modelo de empresa tem algumas centenas.</summary>
    private const int MaximoDeEstilos = 5_000;
    private const long MaiorParteDeEstilos = 4 * 1024 * 1024;

    /// <summary>Tipos e vínculos do pacote, somados. A biblioteca os guarda todos ao abrir o arquivo.</summary>
    private const long MaiorIndiceDoPacote = 4 * 1024 * 1024;

    /// <summary>O leitor nunca esquece um nome de tag ou de atributo. O formato inteiro tem uns 2 mil.</summary>
    private const int MaximoDeNomes = 10_000;
    private const int CaracteresDosNomes = 1_000_000;

    /// <summary>Um documento de verdade não chega perto. Milhões de níveis também encheriam a memória.</summary>
    private const int MaiorProfundidade = 256;

    private const int MaiorCadeiaDeEstilos = 10;
    private const int ElementosPorConferencia = 1_000;

    public FormatoDeArquivo Formato => FormatoDeArquivo.Docx;

    public void Ler(Stream arquivo, ColetorDeParagrafos coletor)
    {
        var partes = Medir(arquivo, coletor);

        // Vínculos com endereços de fora não são seguidos, e o leitor de XML do pacote recusa DTD.
        using var docx = WordprocessingDocument.Open(
            arquivo, isEditable: false, new OpenSettings { AutoSave = false });
        var principal = docx.MainDocumentPart ?? throw ArquivoRecusadoException.Ilegivel();
        var estilos = principal.StyleDefinitionsPart is { } parte
            ? LerEstilos(parte, partes, coletor)
            : [];
        new LeituraDoCorpo(coletor, estilos, TemMarcasDePagina(principal, partes, coletor))
            .Ler(principal, partes);
    }

    /// <summary>
    /// Descompacta tudo uma vez, sem guardar, só para contar. O tamanho escrito no ZIP pode mentir.
    /// O problema de uma parte só importa se ela for lida: anexos de outros programas ficam de fora.
    /// </summary>
    private static Dictionary<string, Medida> Medir(
        Stream arquivo, ColetorDeParagrafos coletor)
    {
        var limites = coletor.Limites;
        var partes = IndiceDoZip.Abrir(arquivo)?.Contar(limites.PartesDoDocx)
            ?? throw ArquivoRecusadoException.Ilegivel();
        if (partes > limites.PartesDoDocx)
        {
            throw ArquivoRecusadoException.GrandeDemais();
        }

        arquivo.Position = 0;
        using var zip = new ZipArchive(arquivo, ZipArchiveMode.Read, leaveOpen: true);
        var pedaco = new byte[64 * 1024];
        var medidas = new Dictionary<string, Medida>(StringComparer.OrdinalIgnoreCase);
        long total = 0;
        long indice = 0;
        foreach (var item in zip.Entries)
        {
            var medidor = EhXml(item.FullName) ? new MedidorDeXml() : null;
            long tamanho = 0;
            ArquivoRecusadoException? problema = null;
            using var conteudo = item.Open();
            while (conteudo.Read(pedaco) is > 0 and var lidos)
            {
                coletor.ConferirTempo();
                tamanho += lidos;
                total += lidos;
                indice += EhIndice(item.FullName) ? lidos : 0;
                if (total > limites.BytesDoDocx || indice > MaiorIndiceDoPacote)
                {
                    throw ArquivoRecusadoException.GrandeDemais();
                }

                problema ??= medidor?.Medir(pedaco.AsSpan(0, lidos), MaiorPedacoDeXml);
                if (problema is not null && EhIndice(item.FullName))
                {
                    throw problema;
                }
            }

            // Se o nome se repete, vale o pior: não dá para saber qual dos dois a biblioteca abriria.
            var nome = NomeDaParte(item.FullName);
            var outra = medidas.GetValueOrDefault(nome);
            medidas[nome] = new(Math.Max(tamanho, outra.Tamanho), problema ?? outra.Problema);
        }

        arquivo.Position = 0;
        return medidas;
    }

    private static string NomeDaParte(string nome) =>
        Uri.UnescapeDataString(nome).Replace('\\', '/').TrimStart('/');

    private static bool EhXml(string nome) =>
        nome.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)
        || EhIndice(nome);

    private static bool EhIndice(string nome) =>
        nome.EndsWith(".rels", StringComparison.OrdinalIgnoreCase)
        || nome.Equals("[Content_Types].xml", StringComparison.OrdinalIgnoreCase);

    /// <summary>Os estilos de título, pelo id, que muda conforme o idioma do Word.</summary>
    private static Dictionary<string, Estilo> LerEstilos(
        StyleDefinitionsPart parte, Dictionary<string, Medida> partes, ColetorDeParagrafos coletor)
    {
        if (partes.GetValueOrDefault(NomeDaParte(parte.Uri.OriginalString)).Tamanho > MaiorParteDeEstilos)
        {
            throw ArquivoRecusadoException.GrandeDemais();
        }

        var estilos = new Dictionary<string, Estilo>();
        Estilo? atual = null;
        var quantos = 0;
        foreach (var leitor in Percorrer(parte, partes, coletor))
        {
            if (!leitor.IsStartElement)
            {
                continue;
            }

            if (leitor.ElementType == typeof(Style))
            {
                if (++quantos > MaximoDeEstilos)
                {
                    throw ArquivoRecusadoException.GrandeDemais();
                }

                atual = new Estilo();
                if (Atributo(leitor, "styleId") is { } id)
                {
                    estilos[id] = atual;
                }
            }
            else if (atual is not null && leitor.ElementType == typeof(StyleName))
            {
                atual.Nome = Atributo(leitor, "val")?.ToLowerInvariant() ?? "";
            }
            else if (atual is not null && leitor.ElementType == typeof(BasedOn))
            {
                atual.Base = Atributo(leitor, "val");
            }
            else if (atual is not null && leitor.ElementType == typeof(OutlineLevel))
            {
                atual.TemNivel = NivelDeTitulo(leitor);
            }
        }

        return estilos;
    }

    /// <summary>
    /// O Word grava onde cada página começou da última vez que a mostrou. Essas marcas já contam as quebras
    /// feitas à mão, e somar as duas contaria páginas em dobro.
    /// </summary>
    private static bool TemMarcasDePagina(
        MainDocumentPart parte, Dictionary<string, Medida> partes, ColetorDeParagrafos coletor) =>
        Percorrer(parte, partes, coletor).Any(l => l.ElementType == typeof(LastRenderedPageBreak));

    /// <summary>Devolve sempre o mesmo leitor, já no próximo elemento.</summary>
    private static IEnumerable<OpenXmlReader> Percorrer(
        OpenXmlPart parte, Dictionary<string, Medida> partes, ColetorDeParagrafos coletor)
    {
        var nome = NomeDaParte(parte.Uri.OriginalString);
        if (!EhXml(nome) || !partes.TryGetValue(nome, out var medida))
        {
            // A conta do começo não olhou o XML dela.
            throw ArquivoRecusadoException.Ilegivel();
        }

        if (medida.Problema is { } problema)
        {
            throw problema;
        }

        // Os espaços entre duas palavras com formatos diferentes vêm sozinhos em um texto.
        using var leitor = OpenXmlReader.Create(parte, readMiscNodes: false, ignoreWhitespace: false);
        var nomes = new HashSet<string>();
        var caracteres = 0;
        for (var lidos = 1; leitor.Read(); lidos++)
        {
            if (leitor.Depth > MaiorProfundidade)
            {
                throw ArquivoRecusadoException.Ilegivel();
            }

            if (leitor.IsStartElement && !CabemNomes(leitor, nomes, ref caracteres))
            {
                throw ArquivoRecusadoException.GrandeDemais();
            }

            if (lidos % ElementosPorConferencia == 0)
            {
                coletor.ConferirTempo();
            }

            yield return leitor;
        }
    }

    private static bool CabemNomes(OpenXmlReader leitor, HashSet<string> nomes, ref int caracteres)
    {
        var novos = Contar(leitor.LocalName) + Contar(leitor.Prefix);
        foreach (var atributo in leitor.Attributes)
        {
            novos += Contar(atributo.LocalName);
        }

        foreach (var (prefixo, endereco) in leitor.NamespaceDeclarations)
        {
            novos += Contar(prefixo) + Contar(endereco);
        }

        caracteres += novos;
        return nomes.Count <= MaximoDeNomes && caracteres <= CaracteresDosNomes;

        int Contar(string nome) => nomes.Add(nome) ? nome.Length : 0;
    }

    private static string? Atributo(OpenXmlReader leitor, string nome)
    {
        foreach (var atributo in leitor.Attributes)
        {
            if (atributo.LocalName == nome)
            {
                return atributo.Value;
            }
        }

        return null;
    }

    /// <summary>De 0 a 8 é título; 9 é texto comum.</summary>
    private static bool NivelDeTitulo(OpenXmlReader leitor) =>
        int.TryParse(Atributo(leitor, "val"), out var nivel) && nivel is >= 0 and <= 8;

    /// <param name="Problema">Por que a parte não pode ser lida. Nulo se pode.</param>
    private readonly record struct Medida(long Tamanho, ArquivoRecusadoException? Problema);

    private sealed class Estilo
    {
        public string Nome { get; set; } = "";

        public string? Base { get; set; }

        public bool TemNivel { get; set; }

        public bool EhTitulo =>
            TemNivel || Nome == "title" || Nome.StartsWith("heading ", StringComparison.Ordinal);

        /// <summary>Linha do sumário, que repete os títulos.</summary>
        public bool EhSumario => Nome.StartsWith("toc ", StringComparison.Ordinal);
    }

    private sealed class ParagrafoAberto
    {
        public StringBuilder Texto { get; } = new();

        public int? Pagina { get; set; }

        public string? Estilo { get; set; }

        public bool TemNivel { get; set; }

        public bool TemNegrito { get; set; }

        public bool TemNormal { get; set; }
    }

    private sealed class LeituraDoCorpo(
        ColetorDeParagrafos coletor, Dictionary<string, Estilo> estilos, bool temMarcas)
    {
        // Uma caixa de texto fica dentro de um parágrafo e tem os próprios parágrafos.
        private readonly Stack<ParagrafoAberto> _abertos = new();
        private readonly List<string> _celulas = [];
        private readonly StringBuilder _celula = new();
        private int _pagina = 1;
        private int? _paginaDaLinha;
        private int _linhasDeTabela;
        private int _celulasAbertas;
        private bool _outraCelula;
        private bool _emTexto;
        private bool _negrito;
        private int? _ignorarAte;

        public void Ler(MainDocumentPart parte, Dictionary<string, Medida> partes)
        {
            foreach (var leitor in Percorrer(parte, partes, coletor))
            {
                if (_ignorarAte is { } nivel)
                {
                    if (leitor.IsEndElement && leitor.Depth <= nivel)
                    {
                        _ignorarAte = null;
                    }
                }
                else if (leitor.IsStartElement)
                {
                    Abrir(leitor);
                }
                else if (leitor.IsEndElement)
                {
                    Fechar(leitor.ElementType);
                }
            }

            coletor.TotalPaginas = _pagina;
        }

        private void Abrir(OpenXmlReader leitor)
        {
            var tipo = leitor.ElementType;
            var paragrafo = _abertos.Count > 0 ? _abertos.Peek() : null;
            if (tipo == typeof(Paragraph))
            {
                _abertos.Push(new ParagrafoAberto());
            }
            else if (tipo == typeof(TableRow))
            {
                _linhasDeTabela++;
            }
            else if (tipo == typeof(TableCell))
            {
                _celulasAbertas++;
            }
            else if (tipo == typeof(AlternateContentFallback) || tipo == typeof(MoveFromRun))
            {
                // Cópia para programas antigos, e texto que uma revisão tirou daqui.
                _ignorarAte = leitor.Depth;
            }
            else if (tipo == typeof(LastRenderedPageBreak))
            {
                _pagina += temMarcas ? 1 : 0;
            }
            else if (paragrafo is null)
            {
                return;
            }
            else if (tipo == typeof(Run))
            {
                (_emTexto, _negrito) = (true, false);
            }
            else if (tipo == typeof(Bold) && _emTexto)
            {
                _negrito = Atributo(leitor, "val") is not ("0" or "false" or "off");
            }
            else if (tipo == typeof(ParagraphStyleId))
            {
                paragrafo.Estilo = Atributo(leitor, "val");
            }
            else if (tipo == typeof(OutlineLevel))
            {
                paragrafo.TemNivel = NivelDeTitulo(leitor);
            }
            else if (tipo == typeof(Text))
            {
                Escrever(paragrafo, leitor.GetText());
            }
            else if (tipo == typeof(NoBreakHyphen))
            {
                Escrever(paragrafo, "-");
            }
            else if (tipo == typeof(TabChar) || tipo == typeof(CarriageReturn))
            {
                Escrever(paragrafo, " ");
            }
            else if (tipo == typeof(Break))
            {
                _pagina += !temMarcas && Atributo(leitor, "type") == "page" ? 1 : 0;
                Escrever(paragrafo, " ");
            }
        }

        private void Escrever(ParagrafoAberto paragrafo, string texto)
        {
            coletor.Contar(texto.Length);
            paragrafo.Texto.Append(texto);
            if (string.IsNullOrWhiteSpace(texto))
            {
                return;
            }

            paragrafo.Pagina ??= _pagina;
            paragrafo.TemNegrito |= _negrito;
            paragrafo.TemNormal |= !_negrito;
        }

        private void Fechar(Type tipo)
        {
            if (tipo == typeof(Run))
            {
                _emTexto = false;
            }
            else if (tipo == typeof(Paragraph) && _abertos.TryPop(out var paragrafo))
            {
                Terminar(paragrafo);
            }
            else if (tipo == typeof(TableCell) && --_celulasAbertas == 0)
            {
                // O texto já foi contado, mas não o que a linha acrescenta a cada célula, até às vazias.
                coletor.Contar(LinhaDeTabela.Acrescimo);
                _celulas.Add(_celula.ToString());
                _celula.Clear();
            }
            else if (tipo == typeof(TableCell))
            {
                // Tabela dentro de uma célula: o texto dela fica na célula de fora.
                _outraCelula = true;
            }
            else if (tipo == typeof(TableRow) && --_linhasDeTabela == 0)
            {
                // Uma célula sozinha não diz nada: a linha inteira vira um parágrafo.
                if (_paginaDaLinha is not null)
                {
                    coletor.Acrescentar(_paginaDaLinha.Value, LinhaDeTabela.Montar(_celulas));
                }

                _celulas.Clear();
                _paginaDaLinha = null;
            }
        }

        private void Terminar(ParagrafoAberto paragrafo)
        {
            var estilo = AcharEstilo(paragrafo.Estilo);
            if (paragrafo.Pagina is not { } pagina || estilo.Sumario)
            {
                return;
            }

            if (_linhasDeTabela > 0)
            {
                _paginaDaLinha ??= pagina;
                _celula.Append(_celula.Length == 0 ? "" : _outraCelula ? " / " : " ").Append(paragrafo.Texto);
                _outraCelula = false;
            }
            else if (coletor.Acrescentar(pagina, paragrafo.Texto.ToString()) is { } lido)
            {
                lido.EhTitulo = estilo.Titulo || paragrafo.TemNivel
                    || Titulos.TemNumeroDeSecao(lido.Texto)
                    || (paragrafo is { TemNegrito: true, TemNormal: false } && Titulos.Cabe(lido.Texto));
            }
        }

        /// <summary>Um estilo próprio da empresa costuma ser baseado em um dos títulos do Word.</summary>
        private (bool Titulo, bool Sumario) AcharEstilo(string? id)
        {
            for (var i = 0; i < MaiorCadeiaDeEstilos && id is not null; i++)
            {
                if (!estilos.TryGetValue(id, out var estilo))
                {
                    break;
                }

                if (estilo.EhTitulo || estilo.EhSumario)
                {
                    return (estilo.EhTitulo, estilo.EhSumario);
                }

                id = estilo.Base;
            }

            return (false, false);
        }
    }
}
