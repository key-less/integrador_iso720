namespace NovaTech.Mensajeria;

/// <summary>Mensaje listo para publicar: el cuerpo ya serializado y sus propiedades AMQP.</summary>
public sealed record MensajeAPublicar(
    string Exchange,
    string ClaveEnrutamiento,
    string MessageId,
    string Tipo,
    ReadOnlyMemory<byte> Cuerpo,
    IReadOnlyDictionary<string, object?>? Encabezados = null)
{
    public const string TipoContenido = "application/json";
}

/// <summary>
/// Abstracción del broker del lado productor. Separarla de RabbitMQ permite probar el outbox y los reintentos con
/// un broker en memoria, sin Docker.
/// </summary>
public interface IPublicadorMensajes
{
    /// <summary>
    /// Publica el mensaje como persistente y espera la confirmación del broker (publisher confirm).
    /// Termina bien solo si el broker confirmó que el mensaje quedó en al menos una cola; si no, lanza
    /// (broker caído, nack, mensaje no enrutable o tiempo agotado), y el llamador decide si reintenta.
    /// </summary>
    Task PublicarAsync(MensajeAPublicar mensaje, CancellationToken cancellationToken = default);
}
