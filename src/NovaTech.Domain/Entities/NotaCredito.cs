namespace NovaTech.Domain.Entities;

/// <summary>Documento que corrige o anula una factura emitida. Nunca se borra una factura: se le emite una nota de crédito.</summary>
public class NotaCredito : BaseEntity
{
    public int FacturaId { get; set; }
    public required string NumeroNota { get; set; }
    public string? NCF { get; set; }
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
    public required string Motivo { get; set; }
    /// <summary>Total de la nota, ITBIS incluido.</summary>
    public decimal Monto { get; set; }
    public decimal MontoItbis { get; set; }
    public bool EsTotal { get; set; }
    /// <summary>Parte de la nota que no se pudo descontar de la cuenta por cobrar porque el cliente ya la había pagado.</summary>
    public decimal SaldoAFavor { get; set; }
    public int UsuarioId { get; set; }

    public Factura Factura { get; set; } = null!;
    public Usuario Usuario { get; set; } = null!;
    public ICollection<DetalleNotaCredito> Detalles { get; set; } = new HashSet<DetalleNotaCredito>();
    public ICollection<ComprobanteElectronico> Comprobantes { get; set; } = new HashSet<ComprobanteElectronico>();
}

public class DetalleNotaCredito : BaseEntity
{
    public int NotaCreditoId { get; set; }
    public int DetalleVentaId { get; set; }
    public int Cantidad { get; set; }
    /// <summary>Importe sin ITBIS de las unidades devueltas.</summary>
    public decimal Importe { get; set; }

    public NotaCredito NotaCredito { get; set; } = null!;
    public DetalleVenta DetalleVenta { get; set; } = null!;
}
