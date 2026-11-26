using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace NovaTech.Application.Mensajeria;

/// <summary>
/// Servicio en segundo plano de la Web que vacía el outbox hacia RabbitMQ. Si el broker está caído no pierde
/// nada: las filas siguen pendientes y el servicio espera cada vez más (backoff exponencial con techo) hasta
/// que el broker vuelva.
/// </summary>
public sealed class PublicadorOutbox : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly MensajeriaOptions _opciones;
    private readonly ILogger<PublicadorOutbox> _logger;

    public PublicadorOutbox(IServiceScopeFactory scopes, IOptions<MensajeriaOptions> opciones, ILogger<PublicadorOutbox> logger)
    {
        _scopes = scopes;
        _opciones = opciones.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_opciones.Habilitada)
        {
            _logger.LogInformation("Publicador del outbox deshabilitado (Mensajeria:Habilitada = false). Los eventos quedan en el outbox.");
            return;
        }

        var intervalo = TimeSpan.FromSeconds(Math.Max(1, _opciones.IntervaloSegundos));
        var maximo = TimeSpan.FromSeconds(Math.Max(_opciones.IntervaloSegundos, _opciones.BackoffMaximoSegundos));
        var fallosSeguidos = 0;

        while (!stoppingToken.IsCancellationRequested)
        {
            var loteLleno = false;
            try
            {
                using var scope = _scopes.CreateScope();
                var procesador = scope.ServiceProvider.GetRequiredService<ProcesadorOutbox>();
                var tamanoLote = TamanoLoteEfectivo(_opciones.TamanoLote);
                var resultado = await procesador.PublicarPendientesAsync(tamanoLote, stoppingToken);

                fallosSeguidos = resultado.Fallidos > 0 ? fallosSeguidos + 1 : 0;
                loteLleno = resultado.Fallidos == 0 && resultado.Publicados >= tamanoLote;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                // Falla de la base de datos u otra inesperada: el servicio no debe morir, solo esperar y reintentar.
                fallosSeguidos++;
                _logger.LogError(e, "Error al revisar el outbox; se reintentará.");
            }

            if (loteLleno) continue;

            try
            {
                await Task.Delay(CalcularEspera(fallosSeguidos, intervalo, maximo), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    /// <summary>Sin fallos espera el intervalo normal; con fallos seguidos lo duplica cada vez, hasta el máximo.</summary>
    public static TimeSpan CalcularEspera(int fallosSeguidos, TimeSpan intervalo, TimeSpan maximo)
    {
        if (fallosSeguidos <= 0) return intervalo;
        var factor = Math.Pow(2, Math.Min(fallosSeguidos, 16));
        var espera = TimeSpan.FromMilliseconds(intervalo.TotalMilliseconds * factor);
        return espera > maximo ? maximo : espera;
    }

    public static int TamanoLoteEfectivo(int configurado) => Math.Max(1, configurado);
}
