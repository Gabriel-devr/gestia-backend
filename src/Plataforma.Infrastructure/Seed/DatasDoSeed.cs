using System.Globalization;
using Plataforma.Application.Comum;

namespace Plataforma.Infrastructure.Seed;

/// <summary>
/// Traz as datas dos exemplos para perto de hoje. Eles foram escritos como se hoje fosse 22/12/2026,
/// então <c>2026-12-23</c> vira sempre o amanhã de quem roda o seed.
/// </summary>
internal sealed class DatasDoSeed(IRelogio relogio)
{
    private static readonly DateOnly HojeNosExemplos = new(2026, 12, 22);

    /// <summary>Um só, para o que for trazido para agora não trocar de ordem.</summary>
    private readonly DateTimeOffset _agora = relogio.Agora;

    /// <summary>Dia no calendário do fuso configurado, que pode estar no futuro.</summary>
    public DateOnly Dia(string dia) => Trazer(
        DateOnly.ParseExact(dia, "yyyy-MM-dd", CultureInfo.InvariantCulture));

    /// <summary>Dia e hora juntos, como em <c>2026-12-14 10:30</c>.</summary>
    public DateTimeOffset InstanteDe(string diaEHora)
    {
        var lido = DateTime.ParseExact(diaEHora, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        return Instante(Trazer(DateOnly.FromDateTime(lido)), lido.Hour, lido.Minute);
    }

    /// <summary>Instante no fuso configurado. Nunca passa de agora.</summary>
    public DateTimeOffset Instante(string dia, int hora = 9, int minuto = 0) =>
        Instante(Dia(dia), hora, minuto);

    private DateOnly Trazer(DateOnly dia) =>
        relogio.Hoje.AddDays(dia.DayNumber - HojeNosExemplos.DayNumber);

    /// <summary>O mesmo, para um dia que já é do calendário de hoje.</summary>
    public DateTimeOffset Instante(DateOnly dia, int hora, int minuto)
    {
        var instante = relogio.Periodo(dia, dia).Inicio.AddHours(hora).AddMinutes(minuto);
        return instante < _agora ? instante : _agora;
    }
}
