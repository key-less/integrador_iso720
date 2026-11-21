namespace NovaTech.Worker.Correo;

/// <summary>
/// Conversión UTC → hora de República Dominicana (UTC-4, sin horario de verano). Es la misma regla de
/// <c>HoraDominicana</c> de Application; se repite aquí porque el Worker no referencia Application.
/// </summary>
public static class FechaDominicana
{
    public static readonly TimeSpan Desfase = TimeSpan.FromHours(-4);

    /// <summary>Una fecha sin zona (Unspecified) se interpreta como UTC, que es como viaja en el evento.</summary>
    public static DateTime DesdeUtc(DateTime fecha)
    {
        var utc = fecha.Kind == DateTimeKind.Local ? fecha.ToUniversalTime() : fecha;
        return DateTime.SpecifyKind(utc, DateTimeKind.Unspecified) + Desfase;
    }

    /// <summary>Día calendario dominicano de un instante UTC.</summary>
    public static DateTime Desde(DateTime fechaUtc) => DesdeUtc(fechaUtc).Date;
}
