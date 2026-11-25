namespace NovaTech.Domain.Entities;

/// <summary>
/// Fila de la bandeja de salida (patrón outbox transaccional). Se graba en la misma transacción que la operación
/// de negocio que origina el evento, de modo que nunca existe una venta sin su evento ni un evento sin su venta.
/// Un proceso aparte (<c>PublicadorOutbox</c>) la publica en el broker y marca <see cref="PublicadoEn"/>.
/// </summary>
public class MensajeSalida
{
    public long Id { get; set; }
    /// <summary>Identificador del evento; viaja como <c>MessageId</c> y es la clave de idempotencia del consumidor.</summary>
    public Guid EventoId { get; set; }
    public required string Tipo { get; set; }
    public required string ClaveEnrutamiento { get; set; }
    /// <summary>Cuerpo JSON exacto que se publica; se guarda serializado para que la publicación no dependa del código actual.</summary>
    public required string Contenido { get; set; }
    public DateTime CreadoEn { get; set; } = DateTime.UtcNow;
    /// <summary>Nulo mientras el broker no haya confirmado la publicación (publisher confirm).</summary>
    public DateTime? PublicadoEn { get; set; }
    public int Intentos { get; set; }
    public string? UltimoError { get; set; }
}
