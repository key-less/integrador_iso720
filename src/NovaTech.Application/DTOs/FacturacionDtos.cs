using System.ComponentModel.DataAnnotations;
using NovaTech.Domain.Enums;

namespace NovaTech.Application.DTOs;

public record FacturaListItemDto(
    int Id,
    string NumeroFactura,
    string? NCF,
    DateTime FechaEmision,
    string Cliente,
    string Vendedor,
    MetodoPago MetodoPago,
    EstadoFactura EstadoFactura,
    decimal MontoTotal);

public record FacturaDetalleDto(
    int Id,
    string NumeroFactura,
    string? NCF,
    DateTime FechaEmision,
    DateTime FechaVencimiento,
    MetodoPago MetodoPago,
    EstadoFactura EstadoFactura,
    string Cliente,
    string DocumentoCliente,
    string? DireccionCliente,
    string Vendedor,
    string NumeroVenta,
    decimal SubTotal,
    decimal DescuentoTotal,
    decimal ImpuestoTotal,
    decimal MontoTotal,
    decimal? SaldoPendiente,
    IReadOnlyList<VentaLineaDetalleDto> Lineas);

public class FacturaFiltroViewModel : IValidatableObject
{
    [Display(Name = "Desde")]
    public DateOnly? Desde { get; set; }

    [Display(Name = "Hasta")]
    public DateOnly? Hasta { get; set; }

    [Display(Name = "Cliente")]
    public int? ClienteId { get; set; }

    [Display(Name = "Estado")]
    public EstadoFactura? Estado { get; set; }

    [StringLength(ConsultaListado.LongitudBusquedaMaxima)]
    [Display(Name = "Factura o NCF")]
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

public record CuentaPorCobrarListItemDto(
    int Id,
    int FacturaId,
    string NumeroFactura,
    string Cliente,
    DateTime FechaEmision,
    DateTime FechaVencimiento,
    decimal MontoOriginal,
    decimal SaldoPendiente,
    EstadoCuenta EstadoCuenta,
    int DiasVencida,
    DateTime? UltimoPago);

public class CuentaPorCobrarFiltroViewModel
{
    [Display(Name = "Cliente")]
    public int? ClienteId { get; set; }

    [Display(Name = "Estado")]
    public EstadoCuenta? Estado { get; set; }

    public int Pagina { get; set; } = 1;
    public int TamanoPagina { get; set; } = ConsultaListado.TamanoPaginaPorDefecto;
}

public class PagoCuentaViewModel
{
    public int CuentaId { get; set; }

    [Display(Name = "Monto del pago")]
    [Required(ErrorMessage = "El monto del pago es obligatorio")]
    [Range(0.01, 100_000_000, ErrorMessage = "El monto del pago debe ser mayor a 0")]
    public decimal Monto { get; set; }
}

public record ResultadoPago(bool Exito, string Mensaje, decimal? SaldoRestante = null);
