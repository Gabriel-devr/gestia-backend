namespace Plataforma.Application.Indexacao;

/// <summary>Limites que protegem a memória do serviço e a cota do plano gratuito.</summary>
public sealed class OpcoesIndexacao
{
    /// <summary>De um DOCX descompactado, somando todas as partes.</summary>
    public long BytesDoDocx { get; set; } = 100 * 1024 * 1024;

    public int PartesDoDocx { get; set; } = 2_000;

    public int PaginasDoPdf { get; set; } = 500;

    public int Paragrafos { get; set; } = 10_000;

    public int Caracteres { get; set; } = 2_000_000;

    public TimeSpan TempoDeExtracao { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>Ritmo dos pedidos ao serviço de IA durante a indexação.</summary>
    public int PedidosPorMinuto { get; set; } = 30;

    // Com o tempo de extração perto da reserva, outro worker pegaria o documento no meio da leitura.
    public bool Validas =>
        BytesDoDocx > 0 && PartesDoDocx > 0 && PaginasDoPdf > 0 && Paragrafos > 0 && Caracteres > 0
        && TempoDeExtracao > TimeSpan.Zero && TempoDeExtracao <= Reserva.Duracao / 2
        && PedidosPorMinuto > 0;
}
