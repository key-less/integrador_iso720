using NovaTech.Domain.Constants;

namespace NovaTech.Application.Validation;

/// <summary>
/// Reglas de negocio de la venta que dependen de políticas comerciales (no de integridad de datos).
/// Están aisladas aquí para poder ajustarlas sin tocar el flujo transaccional de <c>VentaService</c>.
/// </summary>
public static class PoliticaVentas
{
    /// <summary>Descuento máximo por línea, en porcentaje, según el rol de quien vende (control ABAC sobre el atributo "rol").</summary>
    public static decimal DescuentoMaximoPorcentaje(string? rol) => rol switch
    {
        RolesSistema.Administrador => 30m,
        RolesSistema.Supervisor => 20m,
        RolesSistema.Vendedor => 10m,
        _ => 0m
    };

    /// <summary>
    /// Decide si un cliente puede recibir una venta a crédito.
    /// El exposure es lo que ya debe (saldo pendiente) más lo que se le vende ahora; no puede superar el límite,
    /// y un cliente con facturas vencidas no recibe más crédito hasta ponerse al día.
    /// </summary>
    public static bool CreditoPermitido(decimal limiteCredito, decimal saldoPendiente, decimal totalVenta, bool tieneCuentasVencidas) =>
        limiteCredito > 0
        && !tieneCuentasVencidas
        && saldoPendiente + totalVenta <= limiteCredito;
}
