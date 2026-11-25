namespace NovaTech.Domain.Entities;

/// <summary>
/// Acumulado diario de ventas para la analítica, mantenido por el Worker a partir de los eventos
/// <c>VentaRealizada</c>. La fecha es el día calendario de República Dominicana (UTC-4).
/// </summary>
public class ResumenVentasDiario
{
    public int Id { get; set; }
    public DateTime Fecha { get; set; }
    public int Cantidad { get; set; }
    public decimal Total { get; set; }
    public DateTime ActualizadoEn { get; set; } = DateTime.UtcNow;
    /// <summary>Concurrencia optimista: si dos consumidores actualizan el mismo día, uno falla y se reintenta,
    /// en vez de perder un incremento en silencio.</summary>
    public byte[] RowVersion { get; set; } = [];
}
