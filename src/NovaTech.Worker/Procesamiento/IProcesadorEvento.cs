namespace NovaTech.Worker.Procesamiento;

/// <summary>
/// Lógica de un consumidor, sin nada de RabbitMQ: recibe bytes y encabezados y devuelve qué hacer con el mensaje
/// (Ack, Reintentar o DLQ). Cada tipo de evento tiene el suyo; el <c>ManejadorEntregas</c> es común.
/// </summary>
public interface IProcesadorEvento
{
    Task<ResultadoProcesamiento> ProcesarAsync(MensajeEntrante mensaje, CancellationToken cancellationToken = default);
}
