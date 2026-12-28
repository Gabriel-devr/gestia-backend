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

    /// <summary>Instante no fuso configurado. Nunca passa de agora.</summary>
    public DateTimeOffset Instante(string dia, int hora = 9, int minuto = 0)
    {
        var distancia = DateOnly.ParseExact(dia, "yyyy-MM-dd", CultureInfo.InvariantCulture).DayNumber
            - HojeNosExemplos.DayNumber;
        var trazido = relogio.Hoje.AddDays(distancia);
        var instante = relogio.Periodo(trazido, trazido).Inicio.AddHours(hora).AddMinutes(minuto);
        return instante < _agora ? instante : _agora;
    }
}
