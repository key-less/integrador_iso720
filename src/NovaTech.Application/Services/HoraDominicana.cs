namespace NovaTech.Application.Services;

/// <summary>
/// La base de datos guarda todo en UTC; los usuarios piensan en hora de República Dominicana (UTC-4, sin
/// horario de verano). Este helper centraliza la conversión para que "hoy", los rangos de fechas de los
/// filtros y los vencimientos se calculen igual en ventas, facturación y reportes.
/// </summary>
public static class HoraDominicana
{
    public static readonly TimeSpan Desfase = TimeSpan.FromHours(-4);

    public static DateTime DesdeUtc(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Unspecified) + Desfase;

    public static DateTime Hoy(DateTime? utcAhora = null) => DesdeUtc(utcAhora ?? DateTime.UtcNow).Date;

    /// <summary>00:00 locale del día indicado, expresado en UTC (inclusivo).</summary>
    public static DateTime InicioUtc(DateOnly dia) => dia.ToDateTime(TimeOnly.MinValue) - Desfase;

    /// <summary>00:00 local del día siguiente, expresado en UTC (límite exclusivo).</summary>
    public static DateTime FinExclusivoUtc(DateOnly dia) => dia.AddDays(1).ToDateTime(TimeOnly.MinValue) - Desfase;
}
