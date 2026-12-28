using System.Globalization;
using Microsoft.Extensions.Options;
using Plataforma.Application.Comum;
using Plataforma.Infrastructure.Tempo;

namespace Plataforma.Tests.Unidade;

/// <summary>Em São Paulo o dia vira às 03:00 UTC.</summary>
public sealed class RelogioTests
{
    [Theory]
    [InlineData("2026-12-23T02:59:59.999Z", "2026-12-22")]
    [InlineData("2026-12-23T03:00:00.000Z", "2026-12-23")]
    [InlineData("2027-01-01T02:59:59.999Z", "2026-12-31")]
    public void Hoje_e_o_dia_em_Sao_Paulo(string agora, string esperado)
    {
        Assert.Equal(
            DateOnly.Parse(esperado, CultureInfo.InvariantCulture), Em(agora).Hoje);
    }

    [Theory]
    [InlineData("2027-01-01T02:59:59.999Z", "2026-12-01T03:00Z", "2027-01-01T03:00Z")]
    [InlineData("2027-01-01T03:00:00.000Z", "2027-01-01T03:00Z", "2027-02-01T03:00Z")]
    public void Mes_atual_vai_do_dia_1_ao_dia_1_seguinte(string agora, string inicio, string fim)
    {
        Assert.Equal(new Intervalo(Instante(inicio), Instante(fim)), Em(agora).MesAtual);
    }

    [Fact]
    public void Periodo_inclui_o_ultimo_dia_inteiro()
    {
        var periodo = Em("2026-12-23T12:00Z")
            .Periodo(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 22));

        Assert.Equal(
            new Intervalo(Instante("2026-12-01T03:00Z"), Instante("2026-12-23T03:00Z")), periodo);
    }

    [Fact]
    public void Dia_que_comecou_a_01h_no_horario_de_verao_nao_quebra_o_periodo()
    {
        var dia = new DateOnly(2018, 11, 4);

        var periodo = Em("2026-12-23T12:00Z").Periodo(dia, dia);

        Assert.Equal(
            new Intervalo(Instante("2018-11-04T03:00Z"), Instante("2018-11-05T02:00Z")), periodo);
    }

    [Fact]
    public void Outro_fuso_muda_o_dia()
    {
        Assert.Equal(
            new DateOnly(2026, 12, 22), Em("2026-12-23T03:30Z", "America/Manaus").Hoje);
    }

    private static Relogio Em(string agora, string? fuso = null) => new(
        new TempoParado(Instante(agora)), Options.Create(new OpcoesRelogio { Fuso = fuso }));

    private static DateTimeOffset Instante(string texto) =>
        DateTimeOffset.Parse(texto, CultureInfo.InvariantCulture);

    private sealed class TempoParado(DateTimeOffset agora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => agora;
    }
}
