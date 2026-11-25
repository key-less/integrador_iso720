using NovaTech.Domain.Enums;

namespace NovaTech.Application.Validation;

/// <summary>Tramos de antigüedad de saldos usados por el reporte, el estado de cuenta y los indicadores.</summary>
public enum TramoAntiguedad
{
    /// <summary>Todavía no vence (0 días de atraso o menos).</summary>
    Corriente,
    De1A30,
    De31A60,
    De61A90,
    MasDe90
}

/// <summary>
/// Reglas de cobranza que antes estaban repetidas (y con criterios distintos) en la emisión, el formulario de
/// venta, el dashboard y los reportes. Al vivir en un solo lugar, "vencida" significa lo mismo en toda la aplicación.
/// </summary>
public static class PoliticaCobranza
{
    public static readonly IReadOnlyList<TramoAntiguedad> Tramos =
        [TramoAntiguedad.Corriente, TramoAntiguedad.De1A30, TramoAntiguedad.De31A60, TramoAntiguedad.De61A90, TramoAntiguedad.MasDe90];

    /// <summary>Días de atraso a la fecha indicada; 0 si la cuenta está saldada o todavía no vence.</summary>
    public static int DiasVencida(decimal saldo, DateTime vencimiento, DateTime hoy) =>
        saldo > 0 && vencimiento.Date < hoy.Date ? (hoy.Date - vencimiento.Date).Days : 0;

    /// <summary>
    /// Una cuenta está vencida si tiene saldo, ya pasó su fecha de vencimiento y no está en litigio.
    /// <para>
    /// // DECISIÓN DEL EQUIPO: una cuenta <see cref="EstadoCuenta.EnLitigio"/> (el cliente disputa la factura) no cuenta
    /// como vencida: no bloquea el crédito del cliente ni entra en la cartera vencida de los indicadores, igual que ya
    /// la trataba el reporte de cuentas por cobrar. Su saldo sí sigue sumando a lo que el cliente debe (límite de crédito).
    /// </para>
    /// </summary>
    public static bool EstaVencida(decimal saldo, DateTime vencimiento, EstadoCuenta estado, DateTime hoy) =>
        estado != EstadoCuenta.EnLitigio && DiasVencida(saldo, vencimiento, hoy) > 0;

    /// <summary>Tramo de antigüedad según los días de atraso. Bordes: 0 → Corriente, 1-30, 31-60, 61-90 y 91 en adelante.</summary>
    public static TramoAntiguedad Tramo(int diasAtraso) => diasAtraso switch
    {
        <= 0 => TramoAntiguedad.Corriente,
        <= 30 => TramoAntiguedad.De1A30,
        <= 60 => TramoAntiguedad.De31A60,
        <= 90 => TramoAntiguedad.De61A90,
        _ => TramoAntiguedad.MasDe90
    };

    public static string Texto(TramoAntiguedad tramo) => tramo switch
    {
        TramoAntiguedad.Corriente => "Corriente",
        TramoAntiguedad.De1A30 => "1-30 días",
        TramoAntiguedad.De31A60 => "31-60 días",
        TramoAntiguedad.De61A90 => "61-90 días",
        _ => "Más de 90 días"
    };
}
