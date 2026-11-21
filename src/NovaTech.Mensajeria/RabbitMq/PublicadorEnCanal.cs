using RabbitMQ.Client;

namespace NovaTech.Mensajeria.RabbitMq;

/// <summary>
/// Publica sobre un canal ya abierto con publisher confirms. Lo usan el publicador del outbox y el consumidor
/// (para mandar un mensaje a la cola de reintento antes de hacer ACK del original).
/// </summary>
public sealed class PublicadorEnCanal : IPublicadorMensajes
{
    private readonly IChannel _canal;
    private readonly TimeSpan _tiempoConfirmacion;

    public PublicadorEnCanal(IChannel canal, TimeSpan tiempoConfirmacion)
    {
        _canal = canal;
        _tiempoConfirmacion = tiempoConfirmacion;
    }

    public async Task PublicarAsync(MensajeAPublicar mensaje, CancellationToken cancellationToken = default)
    {
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limite.CancelAfter(_tiempoConfirmacion);

        // mandatory: true hace que un mensaje sin cola de destino vuelva como error (PublishException.IsReturn)
        // en lugar de confirmarse y perderse en silencio.
        await _canal.BasicPublishAsync(mensaje.Exchange, mensaje.ClaveEnrutamiento, mandatory: true,
            basicProperties: Propiedades(mensaje), body: mensaje.Cuerpo, cancellationToken: limite.Token);
    }

    public static BasicProperties Propiedades(MensajeAPublicar mensaje)
    {
        var encabezados = mensaje.Encabezados is null
            ? new Dictionary<string, object?>(StringComparer.Ordinal)
            : new Dictionary<string, object?>(mensaje.Encabezados, StringComparer.Ordinal);
        encabezados[Encabezados.Tipo] = mensaje.Tipo;

        return new BasicProperties
        {
            MessageId = mensaje.MessageId,
            ContentType = MensajeAPublicar.TipoContenido,
            ContentEncoding = "utf-8",
            DeliveryMode = DeliveryModes.Persistent,
            Type = mensaje.Tipo,
            Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds()),
            Headers = encabezados
        };
    }
}
