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
    decimal MontoTotal,
    EstadoDgii? EstadoDgii);

public record FacturaDetalleDto(
    int Id,
    int VentaId,
    string NumeroVenta,
    string NumeroFactura,
    string? NCF,
    EstadoFactura EstadoFactura,
    MetodoPago MetodoPago,
    decimal MontoTotal,
    decimal? SaldoPendiente,
    ComprobanteDto? Comprobante,
    IReadOnlyList<ComprobanteDto> Historial,
    IReadOnlyList<PagoDto> Pagos,
    IReadOnlyList<NotaCreditoResumenDto> Notas,
    DocumentoFiscalDto Documento,
    int ClienteId = 0)
{
    public decimal MontoAcreditado => Notas.Sum(n => n.Monto);

    /// <summary>Una factura se puede acreditar si no está anulada, le queda monto y la DGII aceptó su comprobante.</summary>
    public bool AdmiteNotaCredito =>
        EstadoFactura != EstadoFactura.Anulada
        && MontoAcreditado < MontoTotal
        && (Comprobante is null || Comprobante.Estado is EstadoDgii.Aceptado or EstadoDgii.AceptadoCondicional);

    public bool PendienteDeEnvio => Comprobante?.Estado is EstadoDgii.PendienteEnvio or EstadoDgii.EnProceso;

    public bool Rechazada => Comprobante?.Estado == EstadoDgii.Rechazado;
}

public record ArchivoXml(string Nombre, string Contenido);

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
    DateTime? UltimoPago,
    int ClienteId = 0,
    int? UltimoPagoId = null,
    string? UltimoRecibo = null);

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

    /// <summary>
    /// Clave de idempotencia del cobro. La vista la genera al dibujar el formulario y viaja oculta: un doble clic o
    /// un reenvío del navegador llega con la misma clave y devuelve el recibo ya emitido en lugar de cobrar dos veces.
    /// Si no viene (por ejemplo, un cobro creado desde código), el servicio asigna una nueva.
    /// </summary>
    public Guid? ClaveOperacion { get; set; }

    [Display(Name = "Monto del pago")]
    [Required(ErrorMessage = "El monto del pago es obligatorio")]
    [Range(0.01, 100_000_000, ErrorMessage = "El monto del pago debe ser mayor a 0")]
    public decimal Monto { get; set; }

    [Display(Name = "Método de pago")]
    public MetodoPago MetodoPago { get; set; } = MetodoPago.Efectivo;

    [Display(Name = "Referencia")]
    [StringLength(60, ErrorMessage = "La referencia no puede exceder los 60 caracteres")]
    public string? Referencia { get; set; }
}

/// <summary>Resultado de un cobro. <see cref="EsReintento"/>: la clave ya había generado este recibo y no se cobró de nuevo.</summary>
public record ResultadoPago(bool Exito, string Mensaje, decimal? SaldoRestante = null, int? PagoId = null, string? NumeroRecibo = null, bool EsReintento = false);
