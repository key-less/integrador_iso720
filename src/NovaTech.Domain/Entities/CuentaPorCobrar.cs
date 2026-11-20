using NovaTech.Domain.Enums;

namespace NovaTech.Domain.Entities;

public class CuentaPorCobrar : BaseEntity
{
    public int FacturaId { get; set; }
    public int ClienteId { get; set; }
    public decimal MontoOriginal { get; set; }
    public decimal SaldoPendiente { get; set; }
    public DateTime FechaVencimiento { get; set; }
    public EstadoCuenta EstadoCuenta { get; set; } = EstadoCuenta.AlDia;
    public DateTime? UltimoPago { get; set; }

    public Factura Factura { get; set; } = null!;
    public Cliente Cliente { get; set; } = null!;
    public ICollection<Pago> Pagos { get; set; } = new HashSet<Pago>();
}
