using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NovaTech.Domain.Entities;
using NovaTech.Infrastructure.Data;
using NovaTech.Mensajeria;
using NovaTech.Mensajeria.Eventos;
using NovaTech.Worker.Correo;

namespace NovaTech.Worker.Procesamiento;

/// <summary>
/// Lógica del consumidor de <see cref="VentaRealizada"/>, sin nada de RabbitMQ: recibe bytes y encabezados y
/// devuelve qué hacer con el mensaje (Ack, Reintentar o DLQ). Todo lo que escribe va en una sola transacción:
/// la marca de idempotencia, la auditoría, el resumen diario y la notificación. Si algo falla, no queda nada a medias
/// y el mensaje se puede reprocesar desde cero.
/// </summary>
public sealed class ProcesadorVentaRealizada : IProcesadorEvento
{
    public const string AccionAuditoria = "VentaRealizadaRecibida";

    private readonly ApplicationDbContext _context;
    private readonly IEscritorCorreos _correos;
    private readonly WorkerOptions _opciones;
    private readonly ILogger<ProcesadorVentaRealizada> _logger;

    public ProcesadorVentaRealizada(ApplicationDbContext context, IEscritorCorreos correos, IOptions<WorkerOptions> opciones,
        ILogger<ProcesadorVentaRealizada> logger)
    {
        _context = context;
        _correos = correos;
        _opciones = opciones.Value;
        _logger = logger;
    }

    public async Task<ResultadoProcesamiento> ProcesarAsync(MensajeEntrante mensaje, CancellationToken cancellationToken = default)
    {
        var intento = Encabezados.LeerIntento(mensaje.Encabezados);
        Guid? eventoId = Guid.TryParse(mensaje.MessageId, out var id) ? id : null;

        try
        {
            SimularFalloSiCorresponde();

            var evento = SerializadorEventos.DeserializarVentaRealizada(mensaje.Cuerpo.Span);
            eventoId = evento.EventoId;

            // Idempotencia, primera barrera: el caso común (reentrega o duplicado) se resuelve con una consulta.
            if (await _context.MensajesProcesados.AnyAsync(m => m.EventoId == evento.EventoId, cancellationToken))
            {
                _logger.LogInformation("Evento {EventoId} duplicado ignorado (venta {VentaId}); se confirma sin repetir la acción.", evento.EventoId, evento.VentaId);
                return new ResultadoProcesamiento(DecisionMensaje.Ack, intento, evento.EventoId, "Duplicado ignorado.", Duplicado: true);
            }

            var detalle = await AplicarAsync(evento, cancellationToken);
            _logger.LogInformation("Evento {EventoId} procesado: {Detalle}", evento.EventoId, detalle);
            return new ResultadoProcesamiento(DecisionMensaje.Ack, intento, evento.EventoId, detalle);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Apagado del Worker: sin Ack ni Nack; el broker reentrega el mensaje cuando el canal se cierra.
            throw;
        }
        catch (Exception e)
        {
            _context.ChangeTracker.Clear();
            var decision = PoliticaReintentos.Decidir(e, intento);
            if (e is EventoYaProcesadoException)
            {
                _logger.LogInformation("Evento {EventoId} duplicado ignorado: otra entrega lo procesó primero.", eventoId);
                return new ResultadoProcesamiento(decision, intento, eventoId, "Duplicado ignorado.", Duplicado: true);
            }

            var nivel = decision == DecisionMensaje.EnviarADlq ? LogLevel.Error : LogLevel.Warning;
            _logger.Log(nivel, e, "Evento {EventoId} falló en el intento {Intento} ({Tipo}, transitorio: {Transitorio}); decisión: {Decision}.",
                eventoId, intento, e.GetType().Name, PoliticaReintentos.EsTransitorio(e), decision);
            return new ResultadoProcesamiento(decision, intento, eventoId, $"{e.GetType().Name}: {e.Message}");
        }
    }

    private async Task<string> AplicarAsync(VentaRealizada evento, CancellationToken cancellationToken)
    {
        await using var transaccion = await _context.Database.BeginTransactionAsync(cancellationToken);

        // Idempotencia, segunda barrera: el índice único reserva el evento. Si otra entrega simultánea lo reservó,
        // este insert falla y se confirma como duplicado.
        _context.MensajesProcesados.Add(new MensajeProcesado
        {
            EventoId = evento.EventoId,
            Tipo = evento.Tipo,
            ProcesadoEn = DateTime.UtcNow,
            Consumidor = _opciones.NombreConsumidor
        });
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            await transaccion.RollbackAsync(CancellationToken.None);
            _context.ChangeTracker.Clear();
            if (await _context.MensajesProcesados.AnyAsync(m => m.EventoId == evento.EventoId, CancellationToken.None))
            {
                throw new EventoYaProcesadoException(evento.EventoId);
            }
            throw;
        }

        var datos = await LeerFacturaAsync(evento, cancellationToken)
            ?? throw new EventoInvalidoException($"La venta {evento.VentaId} del evento {evento.EventoId} no existe o no está facturada.");

        // (a) Auditoría. Se deja constancia si el total del evento no coincide con el de la factura guardada.
        var coincide = datos.Total == evento.Total;
        _context.RegistrosAuditoria.Add(new RegistroAuditoria
        {
            FechaUtc = DateTime.UtcNow,
            UsuarioId = evento.UsuarioId > 0 ? evento.UsuarioId : null,
            UsuarioNombre = _opciones.NombreConsumidor,
            Accion = AccionAuditoria,
            Entidad = nameof(Venta),
            EntidadId = datos.NumeroVenta,
            Detalle = Truncar($"Evento {evento.EventoId}: factura {datos.NumeroFactura} ({datos.Encf}), cliente {evento.ClienteId}, total {evento.Total:N2}."
                + (coincide ? string.Empty : $" ATENCIÓN: la factura guardada suma {datos.Total:N2}."), 1000)
        });

        // (b) Resumen diario para la analítica (upsert). El total se acumula en memoria: es decimal.
        var fecha = FechaDominicana.Desde(evento.Fecha);
        var resumen = await _context.ResumenesVentasDiarios.SingleOrDefaultAsync(r => r.Fecha == fecha, cancellationToken);
        if (resumen is null)
        {
            resumen = new ResumenVentasDiario { Fecha = fecha };
            _context.ResumenesVentasDiarios.Add(resumen);
        }
        resumen.Cantidad++;
        resumen.Total += evento.Total;
        resumen.ActualizadoEn = DateTime.UtcNow;

        // (c) Notificación al cliente: el .eml se escribe antes del commit. Si el commit falla, el reintento
        // sobrescribe el mismo archivo (nombre determinista), así que nunca queda una notificación sin correo.
        var nombre = await _correos.GuardarAsync(ConstructorCorreoVenta.NombreArchivo(datos),
            ConstructorCorreoVenta.Construir(datos, _opciones.Remitente), cancellationToken);
        _context.NotificacionesVenta.Add(new NotificacionVenta
        {
            EventoId = evento.EventoId,
            VentaId = evento.VentaId,
            ClienteEmail = Truncar(datos.ClienteEmail, 256),
            Asunto = Truncar(ConstructorCorreoVenta.Asunto(datos), 200),
            RutaArchivo = nombre,
            CreadaEn = DateTime.UtcNow
        });

        await _context.SaveChangesAsync(cancellationToken);
        await transaccion.CommitAsync(CancellationToken.None);

        return $"venta {datos.NumeroVenta}, factura {datos.NumeroFactura}, total {evento.Total:N2}; resumen del {fecha:yyyy-MM-dd}: {resumen.Cantidad} venta(s); correo {nombre}.";
    }

    /// <summary>Lee la factura de la base (no del evento) para que el correo muestre el documento tal como quedó.</summary>
    private async Task<DatosCorreoVenta?> LeerFacturaAsync(VentaRealizada evento, CancellationToken cancellationToken)
    {
        var venta = await _context.Ventas.IgnoreQueryFilters().AsNoTracking()
            .Include(v => v.Factura)
            .Include(v => v.Cliente)
            .Include(v => v.Detalles).ThenInclude(d => d.Producto)
            .AsSplitQuery()
            .FirstOrDefaultAsync(v => v.Id == evento.VentaId, cancellationToken);
        if (venta?.Factura is null) return null;

        var lineas = venta.Detalles.OrderBy(d => d.Id)
            .Select(d => new LineaCorreo(d.Producto.CodigoSKU, d.Producto.Nombre, d.Cantidad, d.PrecioUnitario, d.Descuento, d.SubTotalLinea))
            .ToList();

        return new DatosCorreoVenta(
            evento.EventoId,
            venta.NumeroVenta,
            venta.Factura.NumeroFactura,
            venta.Factura.NCF,
            venta.Factura.FechaEmision,
            string.IsNullOrWhiteSpace(venta.Cliente.RazonSocial) ? venta.Cliente.NombreCompleto : venta.Cliente.RazonSocial,
            venta.Cliente.NumeroDocumento,
            venta.Cliente.Email,
            venta.MetodoPago.ToString(),
            lineas,
            venta.SubTotal,
            venta.DescuentoTotal,
            venta.ImpuestoTotal,
            venta.Factura.MontoTotal);
    }

    private void SimularFalloSiCorresponde()
    {
        switch (_opciones.SimularFallo)
        {
            case ModoSimulacionFallo.Transitorio:
                throw new TimeoutException("Fallo transitorio simulado (Worker:SimularFallo = transitorio).");
            case ModoSimulacionFallo.Poison:
                throw new EventoInvalidoException("Mensaje ilegible simulado (Worker:SimularFallo = poison).");
        }
    }

    private static string Truncar(string texto, int maximo) => texto.Length <= maximo ? texto : texto[..maximo];
}
