using RabbitMQ.Client;

namespace NovaTech.Mensajeria.RabbitMq;

/// <summary>Declara en el broker la topología descrita en <see cref="Topologia"/>. Es idempotente.</summary>
public static class TopologiaRabbitMq
{
    public static async Task DeclararAsync(IChannel canal, CancellationToken cancellationToken = default)
    {
        foreach (var exchange in Topologia.Exchanges)
        {
            await canal.ExchangeDeclareAsync(exchange.Nombre, exchange.Tipo, durable: true, autoDelete: false, cancellationToken: cancellationToken);
        }

        foreach (var cola in Topologia.Colas)
        {
            await canal.QueueDeclareAsync(cola.Nombre, durable: true, exclusive: false, autoDelete: false,
                arguments: new Dictionary<string, object?>(cola.Argumentos), cancellationToken: cancellationToken);
        }

        foreach (var enlace in Topologia.Enlaces)
        {
            await canal.QueueBindAsync(enlace.Cola, enlace.Exchange, enlace.ClaveEnrutamiento, cancellationToken: cancellationToken);
        }
    }

    /// <summary>Opciones de un canal con publisher confirms: cada publicación espera el ack del broker.</summary>
    public static CreateChannelOptions CanalConConfirmaciones() =>
        new(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true);
}
