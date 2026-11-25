using NovaTech.Domain.Enums;

namespace NovaTech.Web.Api.Contratos;

/// <summary>Factura electrónica con su comprobante, cobros y notas de crédito.</summary>
public sealed record FacturaApi
{
    /// <example>40</example>
    public int Id { get; init; }

    /// <example>FAC-2026-000040</example>
    public required string NumeroFactura { get; init; }

    /// <summary>e-NCF vigente de la factura.</summary>
    /// <example>E310000000040</example>
    public string? Encf { get; init; }

    /// <summary>Tipo de e-CF. Nulo en facturas anteriores a la facturación electrónica.</summary>
    /// <example>CreditoFiscal</example>
    public TipoEcf? TipoComprobante { get; init; }

    /// <summary>Fecha y hora de emisión (hora local de República Dominicana).</summary>
    public DateTime FechaEmision { get; init; }

    /// <summary>Fecha límite de pago; en ventas de contado coincide con la emisión.</summary>
    public DateTime FechaVencimiento { get; init; }

    /// <example>Emitida</example>
    public EstadoFactura Estado { get; init; }

    /// <example>Credito</example>
    public MetodoPago MetodoPago { get; init; }

    public required ClienteFacturaApi Cliente { get; init; }

    /// <example>Vendedora Demo</example>
    public required string Vendedor { get; init; }

    public required IReadOnlyList<LineaFacturaApi> Lineas { get; init; }

    /// <summary>Suma de importes netos de las líneas, sin ITBIS.</summary>
    /// <example>17000.00</example>
    public decimal SubTotal { get; init; }

    /// <example>0.00</example>
    public decimal DescuentoTotal { get; init; }

    /// <example>3060.00</example>
    public decimal Itbis { get; init; }

    /// <example>20060.00</example>
    public decimal Total { get; init; }

    /// <summary>Saldo por cobrar. Cero en ventas de contado o facturas saldadas.</summary>
    /// <example>20060.00</example>
    public decimal SaldoPendiente { get; init; }

    /// <summary>Comprobante electrónico vigente; nulo en facturas históricas.</summary>
    public ComprobanteApi? Comprobante { get; init; }

    public required IReadOnlyList<PagoApi> Pagos { get; init; }

    public required IReadOnlyList<NotaCreditoApi> NotasCredito { get; init; }
}

/// <summary>Cliente facturado.</summary>
public sealed record ClienteFacturaApi
{
    /// <example>7</example>
    public int Id { get; init; }

    /// <summary>Nombre fiscal (razón social si la tiene).</summary>
    /// <example>Distribuidora Caribe, SRL</example>
    public required string Nombre { get; init; }

    /// <example>131246753</example>
    public required string Documento { get; init; }
}

/// <summary>Línea de la factura.</summary>
public sealed record LineaFacturaApi
{
    /// <example>Memoria RAM DDR5 32 GB</example>
    public required string Producto { get; init; }

    /// <example>RAM-DDR5-32</example>
    public required string Sku { get; init; }

    /// <example>2</example>
    public int Cantidad { get; init; }

    /// <example>8500.00</example>
    public decimal PrecioUnitario { get; init; }

    /// <summary>Monto descontado en la línea.</summary>
    /// <example>0.00</example>
    public decimal Descuento { get; init; }

    /// <example>3060.00</example>
    public decimal Itbis { get; init; }

    /// <summary>Importe neto de la línea (cantidad por precio menos descuento), sin ITBIS.</summary>
    /// <example>17000.00</example>
    public decimal Total { get; init; }
}

/// <summary>Comprobante fiscal electrónico (e-CF).</summary>
public sealed record ComprobanteApi
{
    /// <example>E310000000040</example>
    public required string Encf { get; init; }

    /// <example>Aceptado</example>
    public EstadoDgii EstadoDgii { get; init; }

    /// <summary>Identificador de seguimiento devuelto por la DGII.</summary>
    public string? TrackId { get; init; }

    /// <summary>Código de seguridad (primeros caracteres de la firma digital).</summary>
    /// <example>A1b2C3</example>
    public string? CodigoSeguridad { get; init; }

    public DateTime? FechaFirma { get; init; }

    /// <summary>URL de consulta del timbre en la DGII (la misma que codifica el QR).</summary>
    public string? UrlConsulta { get; init; }
}

/// <summary>Cobro aplicado a la factura.</summary>
public sealed record PagoApi
{
    public DateTime Fecha { get; init; }

    /// <example>5000.00</example>
    public decimal Monto { get; init; }

    /// <example>Transferencia</example>
    public MetodoPago MetodoPago { get; init; }

    /// <example>TRF-889120</example>
    public string? Referencia { get; init; }

    /// <summary>Usuario que registró el cobro.</summary>
    public string? Usuario { get; init; }
}

/// <summary>Nota de crédito emitida contra la factura.</summary>
public sealed record NotaCreditoApi
{
    /// <example>3</example>
    public int Id { get; init; }

    /// <example>NC-2026-000003</example>
    public required string NumeroNota { get; init; }

    /// <example>E340000000003</example>
    public string? Encf { get; init; }

    public DateTime Fecha { get; init; }

    /// <example>8500.00</example>
    public decimal Monto { get; init; }

    /// <summary>Verdadero si anuló la factura completa.</summary>
    /// <example>false</example>
    public bool EsTotal { get; init; }

    /// <example>Devolución de una unidad defectuosa</example>
    public required string Motivo { get; init; }
}
