using NovaTech.Domain.Enums;

namespace NovaTech.Domain.Entities;

/// <summary>Un cobro aplicado a una cuenta por cobrar. Cada cobro genera un recibo de ingreso numerado.</summary>
public class Pago : BaseEntity
{
    public int CuentaPorCobrarId { get; set; }
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
    public decimal Monto { get; set; }
    public MetodoPago MetodoPago { get; set; }
    public string? Referencia { get; set; }
    public int? UsuarioId { get; set; }

    /// <summary>
    /// Número del recibo de ingreso (<c>REC-00000001</c>), consecutivo y sin huecos. Es nulo solo en los cobros
    /// registrados antes de la versión 3.0: su recibo se muestra como <c>S/N-{Id}</c>, sin inventar un número.
    /// </summary>
    public string? NumeroRecibo { get; set; }

    /// <summary>Clave de idempotencia: un doble clic o un reintento con la misma clave no duplica el cobro.</summary>
    public Guid? ClaveOperacion { get; set; }

    /// <summary>
    /// Saldo de la cuenta justo antes de este cobro. Se congela al cobrar porque el recibo es un documento
    /// histórico: debe decir lo mismo aunque después entren otros cobros o notas de crédito.
    /// </summary>
    public decimal? SaldoAnterior { get; set; }

    public CuentaPorCobrar CuentaPorCobrar { get; set; } = null!;
}
