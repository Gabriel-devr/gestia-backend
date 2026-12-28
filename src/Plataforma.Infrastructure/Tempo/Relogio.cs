using Microsoft.Extensions.Options;
using Plataforma.Application.Comum;

namespace Plataforma.Infrastructure.Tempo;

public sealed class Relogio(TimeProvider tempo, IOptions<OpcoesRelogio> opcoes) : IRelogio
{
    private readonly TimeZoneInfo _fuso = TimeZoneInfo.FindSystemTimeZoneById(opcoes.Value.FusoEmUso);

    public DateTimeOffset Agora => tempo.GetUtcNow();

    public DateOnly Hoje => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(Agora, _fuso).DateTime);

    public Intervalo MesAtual
    {
        get
        {
            var hoje = Hoje;
            var primeiro = new DateOnly(hoje.Year, hoje.Month, 1);
            return new Intervalo(ComecoDoDia(primeiro), ComecoDoDia(primeiro.AddMonths(1)));
        }
    }

    public Intervalo Periodo(DateOnly inicio, DateOnly fim) =>
        new(ComecoDoDia(inicio), ComecoDoDia(fim.AddDays(1)));

    private DateTimeOffset ComecoDoDia(DateOnly dia)
    {
        var local = dia.ToDateTime(TimeOnly.MinValue);

        // No horário de verão brasileiro, que valeu até 2019, o dia da mudança começava à 01:00.
        while (_fuso.IsInvalidTime(local))
        {
            local = local.AddMinutes(30);
        }

        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, _fuso));
    }
}
