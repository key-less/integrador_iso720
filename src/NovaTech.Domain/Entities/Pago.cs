using NovaTech.Domain.Enums;

namespace NovaTech.Domain.Entities;

/// <summary>Un cobro aplicado a una cuenta por cobrar.</summary>
public class Pago : BaseEntity
{
    public int CuentaPorCobrarId { get; set; }
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
    public decimal Monto { get; set; }
    public MetodoPago MetodoPago { get; set; }
    public string? Referencia { get; set; }
    public int? UsuarioId { get; set; }

    public CuentaPorCobrar CuentaPorCobrar { get; set; } = null!;
}
