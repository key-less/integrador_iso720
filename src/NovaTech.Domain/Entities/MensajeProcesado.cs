namespace NovaTech.Domain.Entities;

/// <summary>
/// Registro de idempotencia del consumidor: el índice único sobre <see cref="EventoId"/> garantiza que un evento
/// entregado dos veces (reintento del productor, reentrega del broker o duplicado inyectado) se procese una sola vez.
/// </summary>
public class MensajeProcesado
{
    public long Id { get; set; }
    public Guid EventoId { get; set; }
    public required string Tipo { get; set; }
    public DateTime ProcesadoEn { get; set; } = DateTime.UtcNow;
    /// <summary>Nombre lógico del consumidor que procesó el evento (queda como evidencia en la pantalla de mensajería).</summary>
    public required string Consumidor { get; set; }
}
