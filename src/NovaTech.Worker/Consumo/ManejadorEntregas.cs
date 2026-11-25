using Microsoft.Extensions.Logging;
using NovaTech.Mensajeria;
using NovaTech.Mensajeria.Eventos;
using NovaTech.Worker.Procesamiento;

namespace NovaTech.Worker.Consumo;

/// <summary>Confirmación de una entrega concreta ante el broker (ACK manual).</summary>
public interface ICanalEntrega
{
    Task AckAsync(CancellationToken cancellationToken = default);

    /// <param name="reencolar">false: el broker la manda a la DLQ (dead-letter). true: la vuelve a entregar.</param>
    Task NackAsync(bool reencolar, CancellationToken cancellationToken = default);
}

/// <summary>
/// Une el procesamiento con la confirmación: procesa la entrega y, según la decisión, hace Ack, la copia a la cola
/// de reintento o la manda a la DLQ. El Ack ocurre siempre <b>después</b> del commit del procesador.
/// </summary>
public sealed class ManejadorEntregas
{
    private readonly IProcesadorEvento _procesador;
    private readonly IPublicadorMensajes _publicadorReintentos;
    private readonly ILogger<ManejadorEntregas> _logger;
    private readonly string _colaReintento;
    private readonly string _colaDlq;
    private readonly string _tipoPorDefecto;

    /// <param name="procesador">Lógica del tipo de evento de la cola que se está consumiendo.</param>
    /// <param name="colaReintento">Cola de reintento de esa misma cola (cada cola tiene la suya).</param>
    /// <param name="colaDlq">Su DLQ; solo se usa para el registro.</param>
    /// <param name="tipoPorDefecto">Tipo con el que se republica un mensaje que llegó sin el encabezado <c>x-tipo</c>.</param>
    public ManejadorEntregas(IProcesadorEvento procesador, IPublicadorMensajes publicadorReintentos, ILogger<ManejadorEntregas> logger,
        string colaReintento = Topologia.ColaReintento, string colaDlq = Topologia.ColaDlq, string tipoPorDefecto = VentaRealizada.NombreTipo)
    {
        _procesador = procesador;
        _publicadorReintentos = publicadorReintentos;
        _logger = logger;
        _colaReintento = colaReintento;
        _colaDlq = colaDlq;
        _tipoPorDefecto = tipoPorDefecto;
    }

    public async Task<ResultadoProcesamiento> ManejarAsync(MensajeEntrante mensaje, ICanalEntrega canal, CancellationToken cancellationToken = default)
    {
        var resultado = await _procesador.ProcesarAsync(mensaje, cancellationToken);

        switch (resultado.Decision)
        {
            case DecisionMensaje.Ack:
                await canal.AckAsync(cancellationToken);
                break;

            case DecisionMensaje.EnviarADlq:
                await canal.NackAsync(reencolar: false, cancellationToken);
                _logger.LogError("Mensaje {MessageId} enviado a la DLQ ({Cola}) tras el intento {Intento}: {Detalle}",
                    mensaje.MessageId, _colaDlq, resultado.Intento, resultado.Detalle);
                break;

            case DecisionMensaje.Reintentar:
                await ReintentarAsync(mensaje, resultado, canal, cancellationToken);
                break;
        }

        return resultado;
    }

    /// <summary>
    /// Primero la copia a la cola de reintento (con confirmación del broker) y después el Ack del original. En ese
    /// orden, un corte entre ambos pasos deja a lo sumo un duplicado, que la idempotencia absorbe; al revés se podría
    /// perder el mensaje.
    /// </summary>
    private async Task ReintentarAsync(MensajeEntrante mensaje, ResultadoProcesamiento resultado, ICanalEntrega canal, CancellationToken cancellationToken)
    {
        var siguiente = resultado.Intento + 1;
        try
        {
            await _publicadorReintentos.PublicarAsync(new MensajeAPublicar(
                Topologia.ExchangePorDefecto,
                _colaReintento,
                mensaje.MessageId ?? resultado.EventoId?.ToString() ?? Guid.NewGuid().ToString(),
                mensaje.Tipo ?? _tipoPorDefecto,
                mensaje.Cuerpo,
                Encabezados.ConIntento(mensaje.Encabezados, siguiente)), cancellationToken);
        }
        catch (Exception e) when (e is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // Sin la copia no se puede confirmar el original: se devuelve a la cola para no perderlo.
            _logger.LogWarning(e, "No se pudo mover el mensaje {MessageId} a la cola de reintento; se reencola.", mensaje.MessageId);
            await canal.NackAsync(reencolar: true, cancellationToken);
            return;
        }

        await canal.AckAsync(cancellationToken);
        _logger.LogWarning("Mensaje {MessageId} enviado a {Cola} (x-intento = {Intento}); vuelve en {Segundos} s.",
            mensaje.MessageId, _colaReintento, siguiente, Topologia.RetrasoReintento.TotalSeconds);
    }
}
