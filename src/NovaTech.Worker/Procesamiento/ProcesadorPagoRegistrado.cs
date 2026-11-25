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
/// Lógica del consumidor de <see cref="PagoRegistrado"/>, con el mismo patrón que <see cref="ProcesadorVentaRealizada"/>:
/// recibe bytes y encabezados, decide Ack, Reintentar o DLQ, y todo lo que escribe va en una sola transacción
/// (la marca de idempotencia, la auditoría y la notificación del recibo). El correo con el recibo se arma con los
/// datos del cobro leídos de la base, no con los del evento.
/// </summary>
/// <remarks>
/// El recibo se envía sin adjunto PDF: el generador (<c>IExportadorFactura</c>) vive en Application, que el Worker no
/// referencia, y el emisor que firma el recibo sale de la configuración fiscal de la Web.
/// </remarks>
public sealed class ProcesadorPagoRegistrado : IProcesadorEvento
{
    public const string AccionAuditoria = "PagoRegistradoRecibido";

    private readonly ApplicationDbContext _context;
    private readonly IEscritorCorreos _correos;
    private readonly WorkerOptions _opciones;
    private readonly ILogger<ProcesadorPagoRegistrado> _logger;

    public ProcesadorPagoRegistrado(ApplicationDbContext context, IEscritorCorreos correos, IOptions<WorkerOptions> opciones,
        ILogger<ProcesadorPagoRegistrado> logger)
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

            var evento = SerializadorEventos.DeserializarPagoRegistrado(mensaje.Cuerpo.Span);
            eventoId = evento.EventoId;

            // Idempotencia, primera barrera: el caso común (reentrega o duplicado) se resuelve con una consulta.
            if (await _context.MensajesProcesados.AnyAsync(m => m.EventoId == evento.EventoId, cancellationToken))
            {
                _logger.LogInformation("Evento {EventoId} duplicado ignorado (recibo {Recibo}); se confirma sin repetir la acción.", evento.EventoId, evento.NumeroRecibo);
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

    private async Task<string> AplicarAsync(PagoRegistrado evento, CancellationToken cancellationToken)
    {
        await using var transaccion = await _context.Database.BeginTransactionAsync(cancellationToken);

        // Idempotencia, segunda barrera: el índice único reserva el evento. Si otra entrega simultánea lo reservó,
        // este insert falla y se confirma como duplicado.
        _context.MensajesProcesados.Add(new MensajeProcesado
        {
            EventoId = evento.EventoId,
            Tipo = evento.Tipo,
            ProcesadoEn = DateTime.UtcNow,
            Consumidor = _opciones.NombreConsumidorRecibos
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

        var datos = await LeerReciboAsync(evento, cancellationToken)
            ?? throw new EventoInvalidoException($"El cobro {evento.PagoId} del evento {evento.EventoId} no existe.");

        // (a) Auditoría. Se deja constancia si el monto del evento no coincide con el del cobro guardado.
        var coincide = datos.Monto == evento.Monto;
        _context.RegistrosAuditoria.Add(new RegistroAuditoria
        {
            FechaUtc = DateTime.UtcNow,
            UsuarioId = evento.UsuarioId is > 0 ? evento.UsuarioId : null,
            UsuarioNombre = _opciones.NombreConsumidorRecibos,
            Accion = AccionAuditoria,
            Entidad = nameof(Pago),
            EntidadId = datos.NumeroRecibo,
            Detalle = Truncar($"Evento {evento.EventoId}: recibo {datos.NumeroRecibo}, factura {datos.NumeroFactura}, cliente {evento.ClienteId}, pago {evento.Monto:N2}, saldo {evento.SaldoNuevo:N2}."
                + (coincide ? string.Empty : $" ATENCIÓN: el cobro guardado suma {datos.Monto:N2}."), 1000)
        });

        // (b) Notificación al cliente: el .eml se escribe antes del commit. Si el commit falla, el reintento
        // sobrescribe el mismo archivo (nombre determinista), así que nunca queda una notificación sin correo.
        var nombre = await _correos.GuardarAsync(ConstructorCorreoRecibo.NombreArchivo(datos),
            ConstructorCorreoRecibo.Construir(datos, _opciones.Remitente), cancellationToken);
        _context.NotificacionesPago.Add(new NotificacionPago
        {
            EventoId = evento.EventoId,
            PagoId = evento.PagoId,
            NumeroRecibo = Truncar(datos.NumeroRecibo, 30),
            ClienteEmail = Truncar(datos.ClienteEmail, 256),
            Asunto = Truncar(ConstructorCorreoRecibo.Asunto(datos), 200),
            RutaArchivo = nombre,
            CreadaEn = DateTime.UtcNow
        });

        await _context.SaveChangesAsync(cancellationToken);
        await transaccion.CommitAsync(CancellationToken.None);

        return $"recibo {datos.NumeroRecibo}, factura {datos.NumeroFactura}, pago {datos.Monto:N2}, saldo {datos.SaldoNuevo:N2}; correo {nombre}.";
    }

    /// <summary>Lee el cobro de la base (no del evento) para que el correo muestre el recibo tal como quedó.</summary>
    private async Task<DatosCorreoRecibo?> LeerReciboAsync(PagoRegistrado evento, CancellationToken cancellationToken)
    {
        var pago = await _context.Pagos.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.Id == evento.PagoId)
            .Select(p => new
            {
                p.NumeroRecibo,
                p.Fecha,
                p.Monto,
                p.MetodoPago,
                p.Referencia,
                p.SaldoAnterior,
                p.UsuarioId,
                p.CreatedBy,
                Factura = p.CuentaPorCobrar.Factura.NumeroFactura,
                Ncf = p.CuentaPorCobrar.Factura.NCF,
                MontoFactura = p.CuentaPorCobrar.Factura.MontoTotal,
                p.CuentaPorCobrar.Cliente.RazonSocial,
                p.CuentaPorCobrar.Cliente.NombreCompleto,
                p.CuentaPorCobrar.Cliente.NumeroDocumento,
                p.CuentaPorCobrar.Cliente.Email
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (pago is null) return null;

        var cajero = pago.UsuarioId is { } uid
            ? await _context.Usuarios.IgnoreQueryFilters().AsNoTracking().Where(u => u.Id == uid).Select(u => u.NombreCompleto).FirstOrDefaultAsync(cancellationToken)
            : null;

        return new DatosCorreoRecibo(
            evento.EventoId,
            pago.NumeroRecibo ?? evento.NumeroRecibo,
            pago.Fecha,
            string.IsNullOrWhiteSpace(pago.RazonSocial) ? pago.NombreCompleto : pago.RazonSocial,
            pago.NumeroDocumento,
            pago.Email,
            pago.Factura,
            pago.Ncf,
            pago.MontoFactura,
            pago.SaldoAnterior ?? evento.SaldoNuevo + pago.Monto,
            pago.Monto,
            // El saldo es el de ese momento (el del evento): la cuenta puede haber recibido otros cobros después.
            evento.SaldoNuevo,
            pago.MetodoPago.ToString(),
            pago.Referencia,
            cajero ?? pago.CreatedBy ?? "Sistema");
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
