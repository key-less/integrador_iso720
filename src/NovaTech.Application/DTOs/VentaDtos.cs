using System.ComponentModel.DataAnnotations;
using NovaTech.Domain.Enums;

namespace NovaTech.Application.DTOs;

public class VentaLineaViewModel
{
    [Display(Name = "Producto")]
    [Required(ErrorMessage = "Seleccione un producto")]
    [Range(1, int.MaxValue, ErrorMessage = "Seleccione un producto")]
    public int ProductoId { get; set; }

    [Display(Name = "Cantidad")]
    [Required(ErrorMessage = "La cantidad es obligatoria")]
    [Range(1, 9999, ErrorMessage = "La cantidad debe estar entre 1 y 9999")]
    public int Cantidad { get; set; } = 1;

    [Display(Name = "Descuento (%)")]
    [Range(0, 100, ErrorMessage = "El descuento debe estar entre 0 y 100 %")]
    public decimal DescuentoPorcentaje { get; set; }
}

public class VentaCreateViewModel : IValidatableObject
{
    public const int MaximoLineas = 50;
    public const int MaximoDiasCredito = 120;

    /// <summary>Se genera al abrir el formulario y viaja oculta: es la clave de idempotencia de la venta.</summary>
    [Required]
    public Guid ClaveOperacion { get; set; } = Guid.NewGuid();

    [Display(Name = "Cliente")]
    [Required(ErrorMessage = "Seleccione un cliente")]
    [Range(1, int.MaxValue, ErrorMessage = "Seleccione un cliente")]
    public int ClienteId { get; set; }

    [Display(Name = "Método de pago")]
    [Required(ErrorMessage = "El método de pago es obligatorio")]
    public MetodoPago MetodoPago { get; set; } = MetodoPago.Efectivo;

    [Display(Name = "Días de crédito")]
    [Range(1, MaximoDiasCredito, ErrorMessage = "Los días de crédito deben estar entre 1 y 120")]
    public int DiasCredito { get; set; } = 30;

    public List<VentaLineaViewModel> Lineas { get; set; } = [];

    /// <summary>Solo al editar una prefactura: versión leída, para detectar que otro usuario la cambió.</summary>
    public byte[]? RowVersion { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Lineas.Count == 0)
        {
            yield return new ValidationResult("Agregue al menos un producto a la venta", [nameof(Lineas)]);
        }

        if (Lineas.Count > MaximoLineas)
        {
            yield return new ValidationResult($"Una venta no puede tener más de {MaximoLineas} líneas", [nameof(Lineas)]);
        }

        if (Lineas.GroupBy(l => l.ProductoId).Any(g => g.Count() > 1))
        {
            yield return new ValidationResult("Un producto no puede repetirse en la misma venta; ajuste su cantidad", [nameof(Lineas)]);
        }
    }
}

public record ClienteVentaDto(int Id, string NombreCompleto, string NumeroDocumento, decimal LimiteCredito, decimal SaldoPendiente, bool TieneCuentasVencidas, TipoEcf TipoComprobante)
{
    public decimal CreditoDisponible => Math.Max(0, LimiteCredito - SaldoPendiente);
}

/// <param name="Existencia">Cantidad en inventario; <c>null</c> para quien no tiene <c>Inventario.Ver</c>, que solo sabe si hay existencia.</param>
public record ProductoVentaDto(int Id, string CodigoSKU, string Nombre, decimal PrecioUnitario, int? Existencia, bool HayExistencia);

public record FormularioVentaDto(IReadOnlyList<ClienteVentaDto> Clientes, IReadOnlyList<ProductoVentaDto> Productos, decimal TasaItbis, decimal DescuentoMaximoPorcentaje);

/// <summary>
/// Por qué se rechazó una venta. Viaja junto al mensaje para que quien consume el resultado (la API REST, por ejemplo)
/// pueda reaccionar sin interpretar el texto, que es para personas y puede cambiar de redacción.
/// </summary>
public enum MotivoRechazoVenta
{
    /// <summary>La operación no fue rechazada.</summary>
    Ninguno,
    /// <summary>Los datos de la venta están incompletos o mal formados.</summary>
    Validacion,
    /// <summary>El cliente no existe o está inactivo.</summary>
    ClienteNoDisponible,
    /// <summary>Uno de los productos no existe o está inactivo.</summary>
    ProductoNoDisponible,
    /// <summary>No hay existencia suficiente de un producto.</summary>
    StockInsuficiente,
    /// <summary>La venta a crédito excede el crédito disponible o el cliente tiene cuentas vencidas.</summary>
    CreditoNoPermitido,
    /// <summary>El descuento supera el máximo autorizado para el rol del usuario.</summary>
    DescuentoNoPermitido,
    /// <summary>Otra operación cambió la venta al mismo tiempo (ya fue emitida, por ejemplo).</summary>
    Concurrencia,
    /// <summary>El rango de e-NCF autorizado por la DGII está agotado o vencido.</summary>
    SecuenciaAgotada,
    /// <summary>No se pudo generar o firmar el comprobante electrónico.</summary>
    ErrorEmision,
    /// <summary>El usuario no puede autorizar o rechazar esta venta: le falta el permiso o la venta es suya.</summary>
    AutorizacionNoPermitida
}

public record ResultadoVenta(bool Exito, string Mensaje, int? VentaId = null, string? NumeroVenta = null, string? NumeroFactura = null, bool EsReintento = false, int? FacturaId = null,
    MotivoRechazoVenta Motivo = MotivoRechazoVenta.Ninguno);

public record VentaListItemDto(
    int Id,
    string NumeroVenta,
    string? NumeroFactura,
    DateTime FechaVenta,
    string Cliente,
    string Vendedor,
    MetodoPago? MetodoPago,
    EstadoVenta EstadoVenta,
    decimal TotalGeneral);

public record VentaLineaDetalleDto(int ProductoId, string CodigoSKU, string Producto, int Cantidad, decimal PrecioUnitario, decimal DescuentoPorcentaje, decimal Descuento, decimal SubTotalLinea);

public record VentaDetalleDto(
    int Id,
    string NumeroVenta,
    DateTime FechaVenta,
    int ClienteId,
    string Cliente,
    string DocumentoCliente,
    int VendedorId,
    string Vendedor,
    EstadoVenta EstadoVenta,
    MetodoPago MetodoPago,
    int DiasCredito,
    decimal SubTotal,
    decimal DescuentoTotal,
    decimal ImpuestoTotal,
    decimal TotalGeneral,
    int? FacturaId,
    string? NumeroFactura,
    string? RevisadaPor,
    DateTime? FechaRevision,
    string? MotivoRechazo,
    IReadOnlyList<VentaLineaDetalleDto> Lineas);

public class VentaFiltroViewModel : IValidatableObject
{
    [Display(Name = "Desde")]
    public DateOnly? Desde { get; set; }

    [Display(Name = "Hasta")]
    public DateOnly? Hasta { get; set; }

    [Display(Name = "Cliente")]
    public int? ClienteId { get; set; }

    [Display(Name = "Vendedor")]
    public int? VendedorId { get; set; }

    [Display(Name = "Estado")]
    public EstadoVenta? Estado { get; set; }

    [StringLength(ConsultaListado.LongitudBusquedaMaxima)]
    [Display(Name = "Buscar")]
    public string? Busqueda { get; set; }

    public int Pagina { get; set; } = 1;
    public int TamanoPagina { get; set; } = ConsultaListado.TamanoPaginaPorDefecto;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Desde is { } d && Hasta is { } h && d > h)
        {
            yield return new ValidationResult("La fecha inicial no puede ser posterior a la fecha final", [nameof(Desde)]);
        }
    }
}
