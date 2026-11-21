using RabbitMQ.Client;

namespace NovaTech.Mensajeria.RabbitMq;

/// <summary>Conexión compartida con el broker. Una conexión por proceso; los canales se crean sobre ella.</summary>
public interface IConexionBroker : IAsyncDisposable
{
    Task<IConnection> ObtenerAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Abre la conexión la primera vez que se necesita (no al arrancar), así la aplicación inicia aunque RabbitMQ
/// esté apagado. Con la recuperación automática del cliente, una caída de red reconecta sola y restaura la
/// topología y los consumidores.
/// </summary>
public sealed class ConexionRabbitMq : IConexionBroker
{
    private readonly ConnectionFactory _fabrica;
    private readonly SemaphoreSlim _candado = new(1, 1);
    private IConnection? _conexion;

    public ConexionRabbitMq(RabbitMqOptions opciones, string nombreCliente)
    {
        _fabrica = new ConnectionFactory
        {
            HostName = opciones.Host,
            Port = opciones.Puerto,
            UserName = opciones.Usuario,
            Password = opciones.Clave,
            VirtualHost = opciones.VirtualHost,
            ClientProvidedName = nombreCliente,
            AutomaticRecoveryEnabled = true,
            TopologyRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(5),
            RequestedConnectionTimeout = TimeSpan.FromSeconds(5)
        };
    }

    public async Task<IConnection> ObtenerAsync(CancellationToken cancellationToken = default)
    {
        if (_conexion is { IsOpen: true } abierta) return abierta;

        await _candado.WaitAsync(cancellationToken);
        try
        {
            if (_conexion is { IsOpen: true } otra) return otra;
            if (_conexion is not null) await _conexion.DisposeAsync();
            _conexion = null;
            _conexion = await _fabrica.CreateConnectionAsync(cancellationToken);
            return _conexion;
        }
        finally
        {
            _candado.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_conexion is not null)
        {
            try
            {
                await _conexion.CloseAsync();
            }
            catch (Exception)
            {
                // Al apagar, una conexión ya caída no debe impedir que el proceso termine.
            }
            await _conexion.DisposeAsync();
        }
        _candado.Dispose();
    }
}
