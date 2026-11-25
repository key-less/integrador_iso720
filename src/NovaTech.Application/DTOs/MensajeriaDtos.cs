namespace NovaTech.Application.DTOs;

/// <summary>Estado de una fila del outbox tal como se muestra en la pantalla de Mensajería.</summary>
public enum EstadoMensajeSalida
{
    Pendiente,
    ConError,
    Publicado
}

public record MensajeSalidaDto(
    long Id,
    Guid EventoId,
    string Tipo,
    string ClaveEnrutamiento,
    DateTime CreadoEn,
    DateTime? PublicadoEn,
    int Intentos,
    string? UltimoError,
    string? NumeroVenta,
    decimal? Total,
    string? NumeroRecibo = null)
{
    public EstadoMensajeSalida Estado =>
        PublicadoEn is not null ? EstadoMensajeSalida.Publicado
        : UltimoError is not null ? EstadoMensajeSalida.ConError
        : EstadoMensajeSalida.Pendiente;
}

public record MensajeProcesadoDto(long Id, Guid EventoId, string Tipo, DateTime ProcesadoEn, string Consumidor);

public record NotificacionVentaDto(int Id, Guid EventoId, int VentaId, string ClienteEmail, string Asunto, string RutaArchivo, DateTime CreadaEn);

public record NotificacionPagoDto(int Id, Guid EventoId, int PagoId, string NumeroRecibo, string ClienteEmail, string Asunto, string RutaArchivo, DateTime CreadaEn);

public record ResumenVentasDiarioDto(DateTime Fecha, int Cantidad, decimal Total);

public record PanelMensajeriaDto(
    int TotalPendientes,
    int TotalConError,
    int TotalPublicados,
    int TotalProcesados,
    int TotalNotificaciones,
    IReadOnlyList<MensajeSalidaDto> Salida,
    IReadOnlyList<MensajeProcesadoDto> Procesados,
    IReadOnlyList<NotificacionVentaDto> Notificaciones,
    IReadOnlyList<ResumenVentasDiarioDto> Resumen,
    string UrlPanelRabbitMq,
    bool PublicadorHabilitado,
    IReadOnlyList<NotificacionPagoDto> Recibos)
{
    public int TotalVentasResumen => Resumen.Sum(r => r.Cantidad);
    public decimal MontoResumen => Resumen.Sum(r => r.Total);
}
