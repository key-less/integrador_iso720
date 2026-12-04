using NovaTech.Domain.Enums;

namespace NovaTech.Domain.Entities;

public class Venta : BaseEntity
{
    public required string NumeroVenta { get; set; }
    /// <summary>Clave de idempotencia: un reintento o doble clic con la misma clave no duplica la venta.</summary>
    public Guid? ClaveOperacion { get; set; }
    public int ClienteId { get; set; }
    public int UsuarioId { get; set; }
    public DateTime FechaVenta { get; set; } = DateTime.UtcNow;
    public decimal SubTotal { get; set; }
    public decimal ImpuestoTotal { get; set; }
    public decimal DescuentoTotal { get; set; }
    public decimal TotalGeneral { get; set; }
    public EstadoVenta EstadoVenta { get; set; } = EstadoVenta.Pendiente;
    /// <summary>Forma de pago elegida en la prefactura; la factura la copia al emitirse.</summary>
    public MetodoPago MetodoPago { get; set; } = MetodoPago.Efectivo;
    public int DiasCredito { get; set; }
    /// <summary>Quien autorizó (y emitió) o rechazó la venta. Nunca es quien la vendió.</summary>
    public int? RevisadaPorId { get; set; }
    public DateTime? FechaRevision { get; set; }
    public string? MotivoRechazo { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public Cliente Cliente { get; set; } = null!;
    public Usuario Usuario { get; set; } = null!;
    public Usuario? RevisadaPor { get; set; }
    public ICollection<DetalleVenta> Detalles { get; set; } = new HashSet<DetalleVenta>();
    public Factura? Factura { get; set; }
}
