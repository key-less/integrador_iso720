using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NovaTech.Infrastructure.Data;
using NovaTech.Mensajeria;
using NovaTech.Mensajeria.Eventos;

namespace NovaTech.Worker.Herramientas;

/// <summary>Resultado de una herramienta de demostración: el código de salida del proceso y qué se hizo.</summary>
public sealed record ResultadoHerramienta(int CodigoSalida, string Mensaje, string? MessageId = null);

/// <summary>
/// Inyecta en el broker los dos casos que el flujo normal no produce, para mostrarlos en la demo:
/// un <b>duplicado</b> (el mismo evento otra vez, con el mismo <c>MessageId</c>) y un mensaje <b>poison</b> (JSON roto).
/// Publica en el exchange real con la misma routing key que la Web, así el mensaje recorre el camino completo.
/// </summary>
public sealed class HerramientaDemo
{
    /// <summary>Cuerpo deliberadamente corrupto: el JSON está cortado y <c>ventaId</c> no es un número.</summary>
    public const string CuerpoPoison = "{\"eventoId\":\"no-es-un-guid\",\"tipo\":\"VentaRealizada\",\"ventaId\":\"cuarenta y dos\",\"total\":";

    private readonly ApplicationDbContext _context;
    private readonly IPublicadorMensajes _publicador;
    private readonly ILogger<HerramientaDemo> _logger;

    public HerramientaDemo(ApplicationDbContext context, IPublicadorMensajes publicador, ILogger<HerramientaDemo> logger)
    {
        _context = context;
        _publicador = publicador;
        _logger = logger;
    }

    public Task<ResultadoHerramienta> EjecutarAsync(ComandoWorker comando, CancellationToken cancellationToken = default) => comando.Tipo switch
    {
        TipoComando.PublicarDuplicado => PublicarDuplicadoAsync(comando.EventoId, cancellationToken),
        TipoComando.PublicarPoison => PublicarPoisonAsync(cancellationToken),
        _ => Task.FromResult(new ResultadoHerramienta(2, ComandoWorker.TextoAyuda))
    };

    /// <summary>
    /// Toma el contenido exacto que la Web guardó en el outbox (no lo reconstruye) y lo publica de nuevo. Sin
    /// <paramref name="eventoId"/> usa el último evento ya publicado, que es el caso de la demo.
    /// </summary>
    public async Task<ResultadoHerramienta> PublicarDuplicadoAsync(Guid? eventoId, CancellationToken cancellationToken = default)
    {
        var consulta = _context.MensajesSalida.AsNoTracking();
        var original = eventoId is { } id
            ? await consulta.FirstOrDefaultAsync(m => m.EventoId == id, cancellationToken)
            : await consulta.Where(m => m.PublicadoEn != null).OrderByDescending(m => m.Id).FirstOrDefaultAsync(cancellationToken);

        if (original is null)
        {
            return new ResultadoHerramienta(1, eventoId is null
                ? "No hay eventos publicados en el outbox. Registre una venta en la Web y espere a que se publique."
                : $"El evento {eventoId} no está en el outbox (MensajesSalida).");
        }

        await _publicador.PublicarAsync(new MensajeAPublicar(
            Topologia.ExchangeVentas,
            original.ClaveEnrutamiento,
            original.EventoId.ToString(),
            original.Tipo,
            Encoding.UTF8.GetBytes(original.Contenido)), cancellationToken);

        _logger.LogInformation("Duplicado del evento {EventoId} publicado en {Exchange}.", original.EventoId, Topologia.ExchangeVentas);
        return new ResultadoHerramienta(0,
            $"Duplicado del evento {original.EventoId} publicado. El Worker debe registrar \"duplicado ignorado\" y no crear otra notificación.",
            original.EventoId.ToString());
    }

    public async Task<ResultadoHerramienta> PublicarPoisonAsync(CancellationToken cancellationToken = default)
    {
        var messageId = Guid.NewGuid().ToString();
        await _publicador.PublicarAsync(new MensajeAPublicar(
            Topologia.ExchangeVentas,
            Topologia.ClaveVentaRealizada,
            messageId,
            VentaRealizada.NombreTipo,
            Encoding.UTF8.GetBytes(CuerpoPoison)), cancellationToken);

        _logger.LogInformation("Mensaje poison {MessageId} publicado en {Exchange}.", messageId, Topologia.ExchangeVentas);
        return new ResultadoHerramienta(0,
            $"Mensaje poison {messageId} publicado. El Worker debe hacer Nack sin reencolar y el mensaje debe aparecer en {Topologia.ColaDlq}.",
            messageId);
    }
}
