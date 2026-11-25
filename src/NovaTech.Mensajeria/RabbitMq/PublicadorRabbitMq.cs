using RabbitMQ.Client;

namespace NovaTech.Mensajeria.RabbitMq;

/// <summary>
/// Publicador de larga vida (singleton): mantiene un canal con confirmaciones y declara la topología la primera vez.
/// Si una publicación falla, descarta el canal para que la siguiente arranque con uno nuevo, sin arrastrar un
/// canal cerrado por el broker.
/// </summary>
public sealed class PublicadorRabbitMq : IPublicadorMensajes, IAsyncDisposable
{
    private readonly IConexionBroker _conexion;
    private readonly TimeSpan _tiempoConfirmacion;
    // Las publicaciones se serializan: el outbox publica en orden y un solo canal basta para su volumen.
    private readonly SemaphoreSlim _candado = new(1, 1);
    private IChannel? _canal;

    public PublicadorRabbitMq(IConexionBroker conexion, RabbitMqOptions opciones)
    {
        _conexion = conexion;
        _tiempoConfirmacion = TimeSpan.FromSeconds(Math.Max(1, opciones.TiempoConfirmacionSegundos));
    }

    public async Task PublicarAsync(MensajeAPublicar mensaje, CancellationToken cancellationToken = default)
    {
        await _candado.WaitAsync(cancellationToken);
        try
        {
            var canal = await CanalAsync(cancellationToken);
            await new PublicadorEnCanal(canal, _tiempoConfirmacion).PublicarAsync(mensaje, cancellationToken);
        }
        catch
        {
            await DescartarCanalAsync();
            throw;
        }
        finally
        {
            _candado.Release();
        }
    }

    private async Task<IChannel> CanalAsync(CancellationToken cancellationToken)
    {
        if (_canal is { IsOpen: true }) return _canal;
        await DescartarCanalAsync();

        var conexion = await _conexion.ObtenerAsync(cancellationToken);
        var canal = await conexion.CreateChannelAsync(TopologiaRabbitMq.CanalConConfirmaciones(), cancellationToken);
        await TopologiaRabbitMq.DeclararAsync(canal, cancellationToken);
        _canal = canal;
        return canal;
    }

    private async Task DescartarCanalAsync()
    {
        if (_canal is null) return;
        try
        {
            await _canal.DisposeAsync();
        }
        catch (Exception)
        {
            // El canal ya estaba roto; lo que importa es no reutilizarlo.
        }
        _canal = null;
    }

    public async ValueTask DisposeAsync()
    {
        await DescartarCanalAsync();
        _candado.Dispose();
    }
}
