using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NovaTech.Mensajeria;
using NovaTech.Mensajeria.Eventos;
using NovaTech.Mensajeria.RabbitMq;
using NovaTech.Worker.Procesamiento;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace NovaTech.Worker.Consumo;

/// <summary>Ack/Nack de una entrega de RabbitMQ por su delivery tag.</summary>
internal sealed class CanalEntregaRabbitMq : ICanalEntrega
{
    private readonly IChannel _canal;
    private readonly ulong _deliveryTag;

    public CanalEntregaRabbitMq(IChannel canal, ulong deliveryTag)
    {
        _canal = canal;
        _deliveryTag = deliveryTag;
    }

    public async Task AckAsync(CancellationToken cancellationToken = default) =>
        await _canal.BasicAckAsync(_deliveryTag, multiple: false, cancellationToken);

    public async Task NackAsync(bool reencolar, CancellationToken cancellationToken = default) =>
        await _canal.BasicNackAsync(_deliveryTag, multiple: false, requeue: reencolar, cancellationToken);
}

/// <summary>Recuerda si alguna copia a la cola de reintento falló, para que el consumidor rearme sus canales.</summary>
internal sealed class PublicadorReintentosVigilado : IPublicadorMensajes
{
    private readonly IPublicadorMensajes _interno;

    public PublicadorReintentosVigilado(IPublicadorMensajes interno)
    {
        _interno = interno;
    }

    public bool Fallo { get; private set; }

    public async Task PublicarAsync(MensajeAPublicar mensaje, CancellationToken cancellationToken = default)
    {
        try
        {
            await _interno.PublicarAsync(mensaje, cancellationToken);
        }
        catch
        {
            Fallo = true;
            throw;
        }
    }
}

/// <summary>Una cola que el Worker consume: su cola de reintento, su DLQ y el procesador que le corresponde.</summary>
internal sealed record ColaConsumida(string Cola, string ColaReintento, string ColaDlq, string TipoPorDefecto, Func<IServiceProvider, IProcesadorEvento> Procesador);

/// <summary>
/// Transporte RabbitMQ del consumidor (ventas y recibos de pago): conecta (reintentando si el broker no está), declara la topología, fija
/// <c>BasicQos(prefetch)</c> y consume con <c>autoAck = false</c>. Cada entrega se procesa en su propio scope
/// de DI, con su propio DbContext.
/// </summary>
public sealed class ConsumidorVentasRabbitMq : BackgroundService
{
    private static readonly TimeSpan EsperaInicial = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan EsperaMaxima = TimeSpan.FromSeconds(60);

    /// <summary>Las dos colas del Worker: auditoría de ventas (<c>VentaRealizada</c>) y recibos (<c>PagoRegistrado</c>).</summary>
    private static readonly ColaConsumida[] Colas =
    [
        new(Topologia.ColaAuditoria, Topologia.ColaReintento, Topologia.ColaDlq, VentaRealizada.NombreTipo,
            sp => sp.GetRequiredService<ProcesadorVentaRealizada>()),
        new(Topologia.ColaRecibos, Topologia.ColaRecibosReintento, Topologia.ColaRecibosDlq, PagoRegistrado.NombreTipo,
            sp => sp.GetRequiredService<ProcesadorPagoRegistrado>())
    ];

    private readonly IConexionBroker _conexion;
    private readonly IServiceScopeFactory _scopes;
    private readonly WorkerOptions _opciones;
    private readonly RabbitMqOptions _rabbit;
    private readonly ILogger<ConsumidorVentasRabbitMq> _logger;
    private readonly ILogger<ManejadorEntregas> _loggerManejador;

    public ConsumidorVentasRabbitMq(IConexionBroker conexion, IServiceScopeFactory scopes, IOptions<WorkerOptions> opciones,
        RabbitMqOptions rabbit, ILogger<ConsumidorVentasRabbitMq> logger, ILogger<ManejadorEntregas> loggerManejador)
    {
        _conexion = conexion;
        _scopes = scopes;
        _opciones = opciones.Value;
        _rabbit = rabbit;
        _logger = logger;
        _loggerManejador = loggerManejador;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_opciones.SimularFallo != ModoSimulacionFallo.Ninguno)
        {
            _logger.LogWarning("Modo de demostración activo: Worker:SimularFallo = {Modo}.", _opciones.SimularFallo);
        }

        var espera = EsperaInicial;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumirHastaQueSeCierreAsync(stoppingToken);
                espera = EsperaInicial;
                // Una pausa breve antes de rearmar: si la causa persiste, no se entra en un bucle apretado.
                await Task.Delay(EsperaInicial, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                _logger.LogWarning("RabbitMQ no disponible en {Host}:{Puerto} ({Error}). Nuevo intento en {Segundos} s.",
                    _rabbit.Host, _rabbit.Puerto, e.Message, espera.TotalSeconds);
                try
                {
                    await Task.Delay(espera, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                espera = TimeSpan.FromSeconds(Math.Min(espera.TotalSeconds * 2, EsperaMaxima.TotalSeconds));
            }
        }
    }

    private async Task ConsumirHastaQueSeCierreAsync(CancellationToken stoppingToken)
    {
        var conexion = await _conexion.ObtenerAsync(stoppingToken);
        var opcionesCanal = TopologiaRabbitMq.CanalConConfirmaciones();

        // Dos canales: uno consume (y confirma entregas) y otro publica en la cola de reintento. Así esperar una
        // confirmación de publicación nunca bloquea el despacho de entregas del canal consumidor.
        await using var canal = await conexion.CreateChannelAsync(opcionesCanal, stoppingToken);
        await using var canalReintentos = await conexion.CreateChannelAsync(opcionesCanal, stoppingToken);
        await TopologiaRabbitMq.DeclararAsync(canal, stoppingToken);
        await canal.BasicQosAsync(prefetchSize: 0, prefetchCount: _opciones.Prefetch, global: false, stoppingToken);

        var publicadorReintentos = new PublicadorReintentosVigilado(
            new PublicadorEnCanal(canalReintentos, TimeSpan.FromSeconds(Math.Max(1, _rabbit.TiempoConfirmacionSegundos))));
        var cerrado = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        // Un consumidor por cola, en el mismo canal: cada uno llama a su propio procesador y usa su propia cola de reintento.
        var consumidores = Colas.Select(cola => (Cola: cola, Consumidor: new AsyncEventingBasicConsumer(canal))).ToList();
        foreach (var (cola, consumidor) in consumidores)
        {
            consumidor.ReceivedAsync += async (_, entrega) =>
            {
                await AlRecibirAsync(canal, publicadorReintentos, cola, entrega, stoppingToken);
                // Si la copia a la cola de reintento falló (canal de reintentos roto o cola borrada: mandatory la
                // devuelve), seguir con estos canales solo haría rebotar el mensaje sin fin, sin subir x-intento.
                // Se rearma todo: canales nuevos y topología declarada otra vez.
                if (publicadorReintentos.Fallo) cerrado.TrySetResult();
            };
            // El broker cancela el consumidor (basic.cancel) si la cola se borra; el canal sigue abierto pero ya no
            // llega nada. Se vuelve a suscribir desde cero, lo que también vuelve a declarar la cola.
            consumidor.UnregisteredAsync += (_, _) =>
            {
                cerrado.TrySetResult();
                return Task.CompletedTask;
            };
        }
        AsyncEventHandler<ShutdownEventArgs> alCerrarCanal = (_, _) =>
        {
            // Si cayó la conexión entera, la recuperación automática del cliente restaura canal y consumidor.
            // Si solo se cerró un canal (error de canal), no hay recuperación: se arma todo de nuevo.
            if (conexion.IsOpen) cerrado.TrySetResult();
            return Task.CompletedTask;
        };
        canal.ChannelShutdownAsync += alCerrarCanal;
        canalReintentos.ChannelShutdownAsync += alCerrarCanal;

        foreach (var (cola, consumidor) in consumidores)
        {
            await canal.BasicConsumeAsync(cola.Cola, autoAck: false, consumer: consumidor, cancellationToken: stoppingToken);
            _logger.LogInformation("Worker escuchando {Cola} (prefetch {Prefetch}, ACK manual) como {Consumidor}.",
                cola.Cola, _opciones.Prefetch, _opciones.NombreConsumidor);
        }

        await cerrado.Task.WaitAsync(stoppingToken);
        _logger.LogWarning("El canal consumidor se cerró; se vuelve a conectar.");
    }

    private async Task AlRecibirAsync(IChannel canal, IPublicadorMensajes publicadorReintentos, ColaConsumida cola, BasicDeliverEventArgs entrega, CancellationToken stoppingToken)
    {
        var propiedades = entrega.BasicProperties;
        var encabezados = propiedades.Headers is null
            ? null
            : new Dictionary<string, object?>(propiedades.Headers, StringComparer.Ordinal);
        // El cuerpo solo es válido durante el callback: se copia antes de cualquier await.
        var mensaje = new MensajeEntrante(entrega.Body.ToArray(), propiedades.MessageId,
            Encabezados.LeerTexto(encabezados, Encabezados.Tipo) ?? propiedades.Type, encabezados, entrega.Redelivered);

        try
        {
            using var scope = _scopes.CreateScope();
            var manejador = new ManejadorEntregas(cola.Procesador(scope.ServiceProvider), publicadorReintentos, _loggerManejador,
                cola.ColaReintento, cola.ColaDlq, cola.TipoPorDefecto);
            await manejador.ManejarAsync(mensaje, new CanalEntregaRabbitMq(canal, entrega.DeliveryTag), stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Apagado: el mensaje queda sin confirmar y RabbitMQ lo reentrega al próximo consumidor.
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Error inesperado al manejar la entrega {MessageId}; se reencola.", mensaje.MessageId);
            try
            {
                await canal.BasicNackAsync(entrega.DeliveryTag, multiple: false, requeue: true, CancellationToken.None);
            }
            catch (Exception)
            {
                // Si el canal ya no sirve, el broker reentrega igual al cerrarse.
            }
        }
    }
}
