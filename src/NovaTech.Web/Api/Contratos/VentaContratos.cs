using System.ComponentModel.DataAnnotations;
using NovaTech.Application.DTOs;
using NovaTech.Application.Validation;
using NovaTech.Domain.Enums;

namespace NovaTech.Web.Api.Contratos;

/// <summary>
/// Solicitud de venta. Queda pendiente hasta que otra persona con <c>Ventas.Autorizar</c> la autoriza: solo entonces se
/// descuenta el inventario y se emite la factura. El precio de cada producto sale siempre del catálogo, nunca de la
/// solicitud. <c>claveOperacion</c> la genera el cliente una sola vez por venta: si la solicitud se repite con la misma
/// clave (por un reintento de red, por ejemplo), no se crea otra venta.
/// </summary>
public sealed class SolicitudVenta : IValidatableObject
{
    /// <summary>Clave de idempotencia (UUID) generada por el cliente para esta venta.</summary>
    /// <example>3f2b8c4e-9a1d-4e7b-b1c2-5d6e7f809a1b</example>
    [Required(ErrorMessage = "La clave de operación es obligatoria (UUID generado por el cliente).")]
    public Guid? ClaveOperacion { get; set; }

    /// <summary>Identificador del cliente.</summary>
    /// <example>7</example>
    [Required(ErrorMessage = "El cliente es obligatorio.")]
    [Range(1, int.MaxValue, ErrorMessage = "El cliente es obligatorio.")]
    public int? ClienteId { get; set; }

    /// <summary>Forma de pago: <c>Efectivo</c>, <c>Tarjeta</c>, <c>Transferencia</c> o <c>Credito</c>.</summary>
    /// <example>Credito</example>
    [Required(ErrorMessage = "El método de pago es obligatorio.")]
    public MetodoPago? MetodoPago { get; set; }

    /// <summary>Plazo en días; solo aplica a ventas a crédito. Si se omite se usa 30.</summary>
    /// <example>30</example>
    [Range(1, VentaCreateViewModel.MaximoDiasCredito, ErrorMessage = "Los días de crédito deben estar entre 1 y 120.")]
    public int? DiasCredito { get; set; }

    /// <summary>Productos vendidos (entre 1 y 50, sin repetir producto).</summary>
    [Required(ErrorMessage = "Agregue al menos un producto a la venta.")]
    public List<LineaSolicitudVenta>? Lineas { get; set; }

    /// <summary>
    /// Reglas de forma que comparte con el formulario MVC (<see cref="VentaCreateViewModel"/>): se validan aquí para
    /// responder 400 con el campo exacto, en lugar de llegar al servicio y recibir un rechazo genérico.
    /// </summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (ClaveOperacion == Guid.Empty)
        {
            yield return new ValidationResult("La clave de operación no puede ser el UUID vacío.", [nameof(ClaveOperacion)]);
        }

        // El convertidor de enums acepta números ("metodoPago": 99): se rechaza cualquier valor que no sea un método conocido.
        if (MetodoPago is { } metodo && !Enum.IsDefined(metodo))
        {
            yield return new ValidationResult("El método de pago debe ser Efectivo, Tarjeta, Transferencia o Credito.", [nameof(MetodoPago)]);
        }

        if (Lineas is null) yield break;

        if (Lineas.Count == 0)
        {
            yield return new ValidationResult("Agregue al menos un producto a la venta.", [nameof(Lineas)]);
        }

        if (Lineas.Count > VentaCreateViewModel.MaximoLineas)
        {
            yield return new ValidationResult($"Una venta no puede tener más de {VentaCreateViewModel.MaximoLineas} líneas.", [nameof(Lineas)]);
        }

        if (Lineas.Any(l => l is null))
        {
            yield return new ValidationResult("Las líneas de la venta no pueden ser nulas.", [nameof(Lineas)]);
        }
        else if (Lineas.GroupBy(l => l.ProductoId).Any(g => g.Count() > 1))
        {
            yield return new ValidationResult("Un producto no puede repetirse en la misma venta; ajuste su cantidad.", [nameof(Lineas)]);
        }
    }
}

/// <summary>Línea de la venta.</summary>
public sealed class LineaSolicitudVenta
{
    /// <example>12</example>
    [Range(1, int.MaxValue, ErrorMessage = "Cada línea debe indicar un producto válido.")]
    public int ProductoId { get; set; }

    /// <example>2</example>
    [Range(1, 9999, ErrorMessage = "La cantidad debe estar entre 1 y 9999.")]
    public int Cantidad { get; set; }

    /// <summary>Descuento de la línea en porcentaje. El máximo depende del rol del usuario.</summary>
    /// <example>0</example>
    [Range(0, 100, ErrorMessage = "El descuento debe estar entre 0 y 100 %.")]
    public decimal DescuentoPorcentaje { get; set; }
}

/// <summary>Resultado de autorizar una venta: la factura electrónica emitida.</summary>
public sealed record RespuestaVenta
{
    /// <example>42</example>
    public int VentaId { get; init; }

    /// <example>V-2026-000042</example>
    public required string NumeroVenta { get; init; }

    /// <example>40</example>
    public int FacturaId { get; init; }

    /// <example>F-2026-000040</example>
    public required string NumeroFactura { get; init; }

    /// <summary>Número de comprobante fiscal electrónico.</summary>
    /// <example>E310000000040</example>
    public string? Encf { get; init; }

    /// <summary>Total con ITBIS.</summary>
    /// <example>20060.00</example>
    public decimal Total { get; init; }

    /// <summary>Estado del comprobante ante la DGII. Si quedó pendiente, se reenvía desde la pantalla de facturación.</summary>
    /// <example>Aceptado</example>
    public EstadoDgii? EstadoDgii { get; init; }

    /// <summary>Verdadero si la venta ya existía con la misma <c>claveOperacion</c> y no se duplicó.</summary>
    /// <example>false</example>
    public bool EsReintento { get; init; }

    /// <example>Venta V-2026-000042 registrada y facturada (F-2026-000040, e-NCF E310000000040).</example>
    public required string Mensaje { get; init; }
}

/// <summary>Resultado de enviar una venta: queda pendiente de autorización.</summary>
public sealed record RespuestaSolicitudVenta
{
    /// <example>42</example>
    public int VentaId { get; init; }

    /// <summary>Número provisional; al autorizarla recibe el número definitivo de venta.</summary>
    /// <example>P-2026-000042</example>
    public required string NumeroVenta { get; init; }

    /// <example>Pendiente</example>
    public EstadoVenta Estado { get; init; }

    /// <summary>Total con ITBIS calculado con los precios de hoy.</summary>
    /// <example>20060.00</example>
    public decimal Total { get; init; }

    /// <summary>Verdadero si la venta ya existía con la misma <c>claveOperacion</c> y no se duplicó.</summary>
    /// <example>false</example>
    public bool EsReintento { get; init; }

    /// <example>Venta P-2026-000042 enviada. Queda pendiente hasta que la autorice un supervisor.</example>
    public required string Mensaje { get; init; }
}

/// <summary>Venta en la lista (bandeja de autorización o historial del vendedor).</summary>
public sealed record VentaResumenApi
{
    /// <example>42</example>
    public int Id { get; init; }

    /// <example>P-2026-000042</example>
    public required string NumeroVenta { get; init; }

    public DateTime Fecha { get; init; }

    /// <example>Pendiente</example>
    public EstadoVenta Estado { get; init; }

    /// <example>Constructora del Caribe, SRL</example>
    public required string Cliente { get; init; }

    /// <example>Vendedor Demo</example>
    public required string Vendedor { get; init; }

    /// <example>Efectivo</example>
    public MetodoPago? MetodoPago { get; init; }

    /// <example>20060.00</example>
    public decimal Total { get; init; }

    /// <summary>Solo si ya se autorizó.</summary>
    /// <example>F-2026-000040</example>
    public string? NumeroFactura { get; init; }
}

/// <summary>Venta con sus líneas, su estado de autorización y lo que el usuario puede hacer con ella.</summary>
public sealed record VentaApi
{
    /// <example>42</example>
    public int Id { get; init; }

    /// <example>P-2026-000042</example>
    public required string NumeroVenta { get; init; }

    public DateTime Fecha { get; init; }

    /// <summary><c>Pendiente</c> (espera autorización), <c>Facturada</c>, <c>Rechazada</c> o <c>Anulada</c>.</summary>
    /// <example>Pendiente</example>
    public EstadoVenta Estado { get; init; }

    public required ClienteFacturaApi Cliente { get; init; }

    /// <example>Vendedor Demo</example>
    public required string Vendedor { get; init; }

    /// <example>Efectivo</example>
    public MetodoPago MetodoPago { get; init; }

    /// <example>0</example>
    public int DiasCredito { get; init; }

    public required IReadOnlyList<LineaVentaApi> Lineas { get; init; }

    /// <example>17000.00</example>
    public decimal SubTotal { get; init; }

    /// <example>0.00</example>
    public decimal DescuentoTotal { get; init; }

    /// <example>3060.00</example>
    public decimal Itbis { get; init; }

    /// <example>20060.00</example>
    public decimal Total { get; init; }

    /// <summary>Quien autorizó o rechazó la venta.</summary>
    /// <example>Supervisor Demo</example>
    public string? RevisadaPor { get; init; }

    public DateTime? FechaRevision { get; init; }

    /// <summary>Solo en las rechazadas.</summary>
    /// <example>El cliente no presentó identificación.</example>
    public string? MotivoRechazo { get; init; }

    /// <summary>Factura emitida al autorizarla.</summary>
    /// <example>40</example>
    public int? FacturaId { get; init; }

    /// <example>F-2026-000040</example>
    public string? NumeroFactura { get; init; }

    /// <summary>El usuario puede autorizarla: está pendiente, tiene el permiso y no es quien la vendió.</summary>
    /// <example>true</example>
    public bool PuedeAutorizar { get; init; }

    /// <summary>El usuario puede rechazarla: está pendiente y tiene el permiso.</summary>
    /// <example>true</example>
    public bool PuedeRechazar { get; init; }
}

/// <summary>Línea de una venta.</summary>
public sealed record LineaVentaApi
{
    /// <example>12</example>
    public int ProductoId { get; init; }

    /// <example>RAM-DDR5-32</example>
    public required string Sku { get; init; }

    /// <example>Memoria RAM DDR5 32 GB</example>
    public required string Producto { get; init; }

    /// <example>2</example>
    public int Cantidad { get; init; }

    /// <example>8500.00</example>
    public decimal PrecioUnitario { get; init; }

    /// <example>0</example>
    public decimal DescuentoPorcentaje { get; init; }

    /// <summary>Importe de la línea sin ITBIS, después del descuento.</summary>
    /// <example>17000.00</example>
    public decimal Total { get; init; }
}

/// <summary>Autorización de una venta pendiente. El cuerpo es opcional.</summary>
public sealed class SolicitudAutorizacion
{
    /// <summary>
    /// Total que vio quien autoriza. Si se envía y el precio del catálogo cambió desde entonces, la autorización se rechaza
    /// (400) para que revise el importe nuevo.
    /// </summary>
    /// <example>20060.00</example>
    [Range(0, double.MaxValue, ErrorMessage = "El total confirmado no puede ser negativo.")]
    public decimal? TotalConfirmado { get; set; }
}

/// <summary>Rechazo de una venta pendiente.</summary>
public sealed class SolicitudRechazo
{
    /// <summary>Por qué no se autoriza. Lo ve quien hizo la venta.</summary>
    /// <example>El cliente no presentó identificación.</example>
    [Required(ErrorMessage = "Indique el motivo del rechazo.")]
    [StringLength(PoliticaAutorizacion.MotivoLongitudMaxima, MinimumLength = PoliticaAutorizacion.MotivoLongitudMinima,
        ErrorMessage = "El motivo debe tener entre 5 y 500 caracteres.")]
    public string? Motivo { get; set; }
}
