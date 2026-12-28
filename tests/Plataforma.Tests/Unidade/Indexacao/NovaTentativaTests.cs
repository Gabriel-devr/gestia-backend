using Microsoft.Extensions.Logging.Abstractions;
using Plataforma.Application.Indexacao;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Unidade.Indexacao;

public sealed class NovaTentativaTests
{
    private readonly RelogioDeTeste _relogio = new();
    private int _pedidos;

    [Theory]
    [InlineData(MotivoDaIa.Indisponivel, null, 1.0)]
    [InlineData(MotivoDaIa.Indisponivel, 0.5, 0.5)]
    [InlineData(MotivoDaIa.Indisponivel, 3.0, 3.0)]
    [InlineData(MotivoDaIa.RespostaInvalida, null, null)]
    public async Task Repete_uma_vez_o_que_pode_passar(MotivoDaIa motivo, double? pedida, double? espera)
    {
        Assert.Equal(2, await ExecutarAsync(motivo, pedida, falhas: 1));
        await Assert.ThrowsAsync<IaException>(() => ExecutarAsync(motivo, pedida, falhas: 2));

        Assert.Equal(4, _pedidos);
        Assert.Equal(
            espera is { } segundos ? [segundos, segundos] : [],
            _relogio.Esperas.Select(e => e.TotalSeconds));
    }

    [Theory]
    [InlineData(MotivoDaIa.Indisponivel, 3.1)]
    [InlineData(MotivoDaIa.TempoEsgotado, null)]
    [InlineData(MotivoDaIa.Configuracao, null)]
    [InlineData(MotivoDaIa.PedidoRecusado, null)]
    public async Task Nao_insiste_no_que_nao_passa_em_segundos(MotivoDaIa motivo, double? pedida)
    {
        await Assert.ThrowsAsync<IaException>(() => ExecutarAsync(motivo, pedida, falhas: 1));

        Assert.Equal(1, _pedidos);
    }

    /// <summary>O serviço cheio pede 30 segundos, mas o pico passa antes.</summary>
    [Fact]
    public async Task Sobrecarga_e_tentada_de_novo_logo()
    {
        Assert.Equal(
            2, await ExecutarAsync(MotivoDaIa.Indisponivel, 30, falhas: 1, sobrecarga: true));

        Assert.Equal([2], _relogio.Esperas.Select(e => e.TotalSeconds));
    }

    private async Task<int> ExecutarAsync(
        MotivoDaIa motivo, double? espera, int falhas, bool sobrecarga = false)
    {
        var desta = 0;
        return await new NovaTentativa(_relogio, NullLogger<NovaTentativa>.Instance).ExecutarAsync(
            _ =>
            {
                _pedidos++;
                return ++desta > falhas
                    ? Task.FromResult(desta)
                    : throw new IaException(
                        motivo, espera is { } s ? TimeSpan.FromSeconds(s) : null, sobrecarga);
            },
            TestContext.Current.CancellationToken);
    }
}
