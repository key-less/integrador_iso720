using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NovaTech.Infrastructure.Data;
using NovaTech.Mensajeria;

namespace NovaTech.Application.Mensajeria;

public sealed record ResultadoLoteOutbox(int Revisados, int Publicados, int Fallidos, string? UltimoError);

/// <summary>
/// Un pase del publicador del outbox: intenta filas pendientes en orden de llegada, las publica con confirmación
/// del broker y marca cada una como publicada. Una fila fallida queda pendiente y no impide avanzar con las demás;
/// si hay fallos, el orden global de publicación puede variar. Está separado del <see cref="PublicadorOutbox"/>
/// para probarlo con SQLite y un broker en memoria.
/// </summary>
/// <remarks>
/// La garantía es "al menos una vez": si el proceso muere entre la confirmación del broker y el guardado de
/// <c>PublicadoEn</c>, el mensaje se vuelve a publicar en el siguiente pase. Por eso el consumidor es idempotente.
/// </remarks>
public sealed class ProcesadorOutbox
{
    private const int LongitudMaximaError = 1000;

    /// <summary>
    /// Fallos consecutivos tras los cuales se corta el lote: un evento problemático no bloquea a los demás, pero con
    /// el broker caído todas las filas fallarían (cada una con su espera de confirmación) en cada pase.
    /// </summary>
    public const int MaximoFallosSeguidos = 3;

    private readonly ApplicationDbContext _context;
    private readonly IPublicadorMensajes _publicador;
    private readonly ILogger<ProcesadorOutbox> _logger;

    public ProcesadorOutbox(ApplicationDbContext context, IPublicadorMensajes publicador, ILogger<ProcesadorOutbox> logger)
    {
        _context = context;
        _publicador = publicador;
        _logger = logger;
    }

    public async Task<ResultadoLoteOutbox> PublicarPendientesAsync(int tamanoLote, CancellationToken cancellationToken = default)
    {
        var pendientes = await _context.MensajesSalida
            .Where(m => m.PublicadoEn == null)
            .OrderBy(m => m.Id)
            .Take(Math.Max(1, tamanoLote))
            .ToListAsync(cancellationToken);

        var publicados = 0;
        var fallidos = 0;
        var fallosSeguidos = 0;
        string? ultimoError = null;
        foreach (var mensaje in pendientes)
        {
            try
            {
                // Hoy todos los eventos son del dominio de ventas. Si aparece otro dominio, se agrega la columna Exchange.
                await _publicador.PublicarAsync(new MensajeAPublicar(
                    Topologia.ExchangeVentas,
                    mensaje.ClaveEnrutamiento,
                    mensaje.EventoId.ToString(),
                    mensaje.Tipo,
                    Encoding.UTF8.GetBytes(mensaje.Contenido)), cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception e)
            {
                mensaje.Intentos++;
                mensaje.UltimoError = Truncar($"{e.GetType().Name}: {e.Message}");
                await _context.SaveChangesAsync(CancellationToken.None);
                fallidos++;
                ultimoError = mensaje.UltimoError;
                _logger.LogWarning(e, "No se pudo publicar el evento {EventoId} ({Tipo}); intento {Intentos}. Queda pendiente en el outbox.",
                    mensaje.EventoId, mensaje.Tipo, mensaje.Intentos);

                // La fila fallida queda pendiente para reintento y no bloquea a las demás, salvo que los fallos sean
                // seguidos: eso indica broker caído y insistir solo acumula errores y esperas.
                if (++fallosSeguidos >= MaximoFallosSeguidos) break;
                continue;
            }

            fallosSeguidos = 0;
            mensaje.PublicadoEn = DateTime.UtcNow;
            // Ya está en el broker: este guardado no se cancela, para no volver a publicarlo sin necesidad.
            await _context.SaveChangesAsync(CancellationToken.None);
            publicados++;
            _logger.LogInformation("Evento {EventoId} ({Tipo}) publicado en {Exchange} con clave {Clave}.",
                mensaje.EventoId, mensaje.Tipo, Topologia.ExchangeVentas, mensaje.ClaveEnrutamiento);
        }

        return new ResultadoLoteOutbox(pendientes.Count, publicados, fallidos, ultimoError);
    }

    private static string Truncar(string texto) => texto.Length <= LongitudMaximaError ? texto : texto[..LongitudMaximaError];
}
