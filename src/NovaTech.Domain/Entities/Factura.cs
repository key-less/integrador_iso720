using NovaTech.Domain.Enums;

namespace NovaTech.Domain.Entities;

public class Factura : BaseEntity
{
    public int VentaId { get; set; }
    /// <summary>Usuario que convirtió la prefactura en factura; no modifica la atribución comercial de la venta.</summary>
    public int? UsuarioEmisorId { get; set; }
    public required string NumeroFactura { get; set; }
    public string? NCF { get; set; }
    public DateTime FechaEmision { get; set; } = DateTime.UtcNow;
    public DateTime FechaVencimiento { get; set; }
    public decimal MontoTotal { get; set; }
    public MetodoPago MetodoPago { get; set; }
    public EstadoFactura EstadoFactura { get; set; } = EstadoFactura.Emitida;

    public Venta Venta { get; set; } = null!;
    public Usuario? UsuarioEmisor { get; set; }
    public CuentaPorCobrar? CuentaPorCobrar { get; set; }
    public ICollection<ComprobanteElectronico> Comprobantes { get; set; } = new HashSet<ComprobanteElectronico>();
    public ICollection<NotaCredito> NotasCredito { get; set; } = new HashSet<NotaCredito>();
}
