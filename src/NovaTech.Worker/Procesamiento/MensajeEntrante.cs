namespace NovaTech.Worker.Procesamiento;

/// <summary>
/// Entrega recibida del broker, ya desacoplada de RabbitMQ: el cuerpo copiado y los encabezados. Con esto la lógica
/// de procesamiento se prueba sin broker.
/// </summary>
public sealed record MensajeEntrante(
    ReadOnlyMemory<byte> Cuerpo,
    string? MessageId,
    string? Tipo,
    IReadOnlyDictionary<string, object?>? Encabezados,
    bool Reentregado = false);

/// <summary>Resultado de procesar una entrega: la decisión y lo necesario para registrarla.</summary>
public sealed record ResultadoProcesamiento(DecisionMensaje Decision, int Intento, Guid? EventoId, string Detalle, bool Duplicado = false);
