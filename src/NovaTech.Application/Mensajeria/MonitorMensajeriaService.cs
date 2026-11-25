using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NovaTech.Application.DTOs;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Mensajeria;

public interface IMonitorMensajeriaService
{
    Task<PanelMensajeriaDto> ObtenerPanelAsync(int filas = 15, int dias = 14);

    /// <summary>Notificación por id, para descargar su .eml. Nulo si no existe.</summary>
    Task<NotificacionVentaDto?> ObtenerNotificacionAsync(int id);

    /// <summary>Notificación de un recibo de ingreso por id, para descargar su .eml. Nulo si no existe.</summary>
    Task<NotificacionPagoDto?> ObtenerNotificacionPagoAsync(int id);
}

/// <summary>Consultas de solo lectura de la pantalla Mensajería: outbox, idempotencia, notificaciones y resumen diario.</summary>
public sealed class MonitorMensajeriaService : IMonitorMensajeriaService
{
    private readonly ApplicationDbContext _context;
    private readonly MensajeriaOptions _opciones;

    public MonitorMensajeriaService(ApplicationDbContext context, IOptions<MensajeriaOptions> opciones)
    {
        _context = context;
        _opciones = opciones.Value;
    }

    public async Task<PanelMensajeriaDto> ObtenerPanelAsync(int filas = 15, int dias = 14)
    {
        var pendientes = await _context.MensajesSalida.CountAsync(m => m.PublicadoEn == null);
        var conError = await _context.MensajesSalida.CountAsync(m => m.PublicadoEn == null && m.UltimoError != null);
        var publicados = await _context.MensajesSalida.CountAsync(m => m.PublicadoEn != null);

        var salida = (await _context.MensajesSalida.AsNoTracking().OrderByDescending(m => m.Id).Take(filas).ToListAsync())
            .Select(m =>
            {
                var (numeroVenta, total, numeroRecibo) = LeerResumen(m.Contenido);
                return new MensajeSalidaDto(m.Id, m.EventoId, m.Tipo, m.ClaveEnrutamiento, m.CreadoEn, m.PublicadoEn, m.Intentos, m.UltimoError, numeroVenta, total, numeroRecibo);
            })
            .ToList();

        var procesados = await _context.MensajesProcesados.AsNoTracking().OrderByDescending(m => m.Id).Take(filas)
            .Select(m => new MensajeProcesadoDto(m.Id, m.EventoId, m.Tipo, m.ProcesadoEn, m.Consumidor))
            .ToListAsync();

        var notificaciones = await _context.NotificacionesVenta.AsNoTracking().OrderByDescending(n => n.Id).Take(filas)
            .Select(n => new NotificacionVentaDto(n.Id, n.EventoId, n.VentaId, n.ClienteEmail, n.Asunto, n.RutaArchivo, n.CreadaEn))
            .ToListAsync();

        var recibos = await _context.NotificacionesPago.AsNoTracking().OrderByDescending(n => n.Id).Take(filas)
            .Select(n => new NotificacionPagoDto(n.Id, n.EventoId, n.PagoId, n.NumeroRecibo, n.ClienteEmail, n.Asunto, n.RutaArchivo, n.CreadaEn))
            .ToListAsync();

        // El orden por fecha (no por decimal) es traducible en SQL Server y en SQLite.
        var resumen = await _context.ResumenesVentasDiarios.AsNoTracking().OrderByDescending(r => r.Fecha).Take(dias)
            .Select(r => new ResumenVentasDiarioDto(r.Fecha, r.Cantidad, r.Total))
            .ToListAsync();

        return new PanelMensajeriaDto(
            pendientes,
            conError,
            publicados,
            await _context.MensajesProcesados.CountAsync(),
            // «Correos generados» suma los de venta y los de recibo.
            await _context.NotificacionesVenta.CountAsync() + await _context.NotificacionesPago.CountAsync(),
            salida,
            procesados,
            notificaciones,
            resumen,
            _opciones.UrlPanelRabbitMq,
            _opciones.Habilitada,
            recibos);
    }

    public Task<NotificacionVentaDto?> ObtenerNotificacionAsync(int id) =>
        _context.NotificacionesVenta.AsNoTracking().Where(n => n.Id == id)
            .Select(n => new NotificacionVentaDto(n.Id, n.EventoId, n.VentaId, n.ClienteEmail, n.Asunto, n.RutaArchivo, n.CreadaEn))
            .FirstOrDefaultAsync();

    public Task<NotificacionPagoDto?> ObtenerNotificacionPagoAsync(int id) =>
        _context.NotificacionesPago.AsNoTracking().Where(n => n.Id == id)
            .Select(n => new NotificacionPagoDto(n.Id, n.EventoId, n.PagoId, n.NumeroRecibo, n.ClienteEmail, n.Asunto, n.RutaArchivo, n.CreadaEn))
            .FirstOrDefaultAsync();

    /// <summary>
    /// Lee del JSON guardado lo que ayuda a reconocer el evento en pantalla; si no se puede, no lo muestra. El importe
    /// es <c>total</c> en una venta y <c>monto</c> en un cobro.
    /// </summary>
    private static (string? NumeroVenta, decimal? Total, string? NumeroRecibo) LeerResumen(string contenido)
    {
        try
        {
            using var documento = JsonDocument.Parse(contenido);
            var raiz = documento.RootElement;
            var numero = raiz.TryGetProperty("numeroVenta", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
            var recibo = raiz.TryGetProperty("numeroRecibo", out var r) && r.ValueKind == JsonValueKind.String ? r.GetString() : null;
            decimal? total = raiz.TryGetProperty("total", out var t) && t.ValueKind == JsonValueKind.Number ? t.GetDecimal()
                : raiz.TryGetProperty("monto", out var m) && m.ValueKind == JsonValueKind.Number ? m.GetDecimal()
                : null;
            return (numero, total, recibo);
        }
        catch (JsonException)
        {
            return (null, null, null);
        }
    }
}
