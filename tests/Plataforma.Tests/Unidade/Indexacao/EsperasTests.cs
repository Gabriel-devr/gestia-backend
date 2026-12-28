using Microsoft.Extensions.Options;
using Plataforma.Application.Indexacao;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Unidade.Indexacao;

public sealed class EsperasTests
{
    private static readonly DateTimeOffset Agora = Exemplos.Agora;

    [Fact]
    public void Pausa_dobra_de_um_minuto_a_uma_hora_e_um_sucesso_a_zera()
    {
        var pausa = new PausaDaFila();
        Assert.False(pausa.Vale(Agora));

        Assert.Equal(
            [1, 2, 4, 8, 16, 32, 60, 60],
            Enumerable.Range(0, 8).Select(_ => pausa.CrescerDesde(Agora).TotalMinutes));

        Assert.True(pausa.Vale(Agora.AddMinutes(59)));
        Assert.False(pausa.Vale(Agora.AddMinutes(60)));
        pausa.Zerar();
        Assert.False(pausa.Vale(Agora));
        Assert.Equal(TimeSpan.FromMinutes(1), pausa.CrescerDesde(Agora));
    }

    [Fact]
    public void Configuracao_errada_para_sempre_por_cinco_minutos()
    {
        var pausa = new PausaDaFila();

        Assert.Equal(5, pausa.PararPorConfiguracao(Agora).TotalMinutes);
        Assert.Equal(5, pausa.PararPorConfiguracao(Agora).TotalMinutes);

        Assert.True(pausa.Vale(Agora.AddMinutes(4)));
        Assert.False(pausa.Vale(Agora.AddMinutes(5)));
    }

    [Fact]
    public async Task Ritmo_espaca_os_pedidos_e_desconta_o_tempo_que_ja_passou()
    {
        var tempo = new TempoQuePula();
        var ritmo = new RitmoDaIndexacao(
            tempo, Options.Create(new OpcoesIndexacao { PedidosPorMinuto = 30 }));

        await EsperarAsync();
        Assert.Equal(0, tempo.Segundos);
        await EsperarAsync();
        Assert.Equal(2, tempo.Segundos);
        tempo.Segundos += 1.5;
        await EsperarAsync();
        Assert.Equal(4, tempo.Segundos);
        tempo.Segundos += 60;
        await EsperarAsync();
        Assert.Equal(64, tempo.Segundos);

        Task EsperarAsync() => ritmo.EsperarAVezAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Toda espera termina na hora e adianta o relógio.</summary>
    private sealed class TempoQuePula : TimeProvider
    {
        public double Segundos { get; set; }

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => TimeSpan.FromSeconds(Segundos).Ticks + 1;

        public override ITimer CreateTimer(
            TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Segundos += dueTime.TotalSeconds;
            return base.CreateTimer(callback, state, TimeSpan.Zero, period);
        }
    }
}
