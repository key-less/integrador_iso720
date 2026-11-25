namespace NovaTech.Mensajeria;

/// <summary>
/// Nombres y forma de la topología de RabbitMQ. Productor y consumidor la declaran los dos, de forma idempotente,
/// al conectarse: así no importa cuál arranque primero, y ninguno publica en un exchange que todavía no existe.
/// </summary>
/// <remarks>
/// <code>
///  novatech.ventas (topic) ──venta.realizada──► novatech.auditoria.ventas ──(nack sin requeue)──► novatech.ventas.dlx ──► ….dlq
///                                                     ▲                       │
///                                                     └──── TTL 5 s ──── novatech.auditoria.ventas.reintento ◄── (error transitorio)
/// </code>
/// El evento <c>PagoRegistrado</c> sigue el mismo recorrido con <c>novatech.recibos.pagos</c> (clave <c>pago.registrado</c>),
/// su cola <c>.reintento</c> y su <c>.dlq</c>.
/// La cola de reintento no tiene consumidores: el mensaje espera su TTL y RabbitMQ lo devuelve (dead-letter) a la
/// cola principal a través del exchange por defecto. Es la forma estándar de tener un "retraso" sin plugins.
/// Si se cambian los argumentos de una cola ya creada, RabbitMQ rechaza la declaración (PRECONDITION_FAILED):
/// hay que borrar la cola en la consola de administración antes de arrancar con la configuración nueva.
/// </remarks>
public static class Topologia
{
    public const string ExchangeVentas = "novatech.ventas";
    public const string ExchangeMuertos = "novatech.ventas.dlx";

    public const string ColaAuditoria = "novatech.auditoria.ventas";
    public const string ColaReintento = "novatech.auditoria.ventas.reintento";
    public const string ColaDlq = "novatech.auditoria.ventas.dlq";

    public const string ClaveVentaRealizada = "venta.realizada";

    // Recibos de ingreso (PagoRegistrado): misma forma que la de ventas (principal, reintento y DLQ), en el mismo
    // exchange de ventas y con el mismo exchange de mensajes muertos, pero con colas y claves propias para que un
    // problema con los recibos no detenga la auditoría de ventas ni al revés.
    public const string ColaRecibos = "novatech.recibos.pagos";
    public const string ColaRecibosReintento = "novatech.recibos.pagos.reintento";
    public const string ColaRecibosDlq = "novatech.recibos.pagos.dlq";

    public const string ClavePagoRegistrado = "pago.registrado";

    /// <summary>Exchange por defecto de AMQP: enruta por nombre de cola.</summary>
    public const string ExchangePorDefecto = "";

    /// <summary>Tiempo que un mensaje espera en la cola de reintento antes de volver a la principal.</summary>
    public static readonly TimeSpan RetrasoReintento = TimeSpan.FromSeconds(5);

    public sealed record DeclaracionExchange(string Nombre, string Tipo);

    public sealed record DeclaracionCola(string Nombre, IReadOnlyDictionary<string, object?> Argumentos);

    public sealed record Enlace(string Cola, string Exchange, string ClaveEnrutamiento);

    public static IReadOnlyList<DeclaracionExchange> Exchanges { get; } =
    [
        new(ExchangeVentas, "topic"),
        new(ExchangeMuertos, "direct")
    ];

    public static IReadOnlyList<DeclaracionCola> Colas { get; } =
    [
        new(ColaAuditoria, new Dictionary<string, object?>
        {
            // Un Nack sin requeue (poison o reintentos agotados) manda el mensaje a la DLQ, no lo pierde.
            ["x-dead-letter-exchange"] = ExchangeMuertos,
            ["x-dead-letter-routing-key"] = ColaDlq
        }),
        new(ColaReintento, new Dictionary<string, object?>
        {
            ["x-message-ttl"] = (int)RetrasoReintento.TotalMilliseconds,
            ["x-dead-letter-exchange"] = ExchangePorDefecto,
            ["x-dead-letter-routing-key"] = ColaAuditoria
        }),
        new(ColaDlq, new Dictionary<string, object?>()),
        new(ColaRecibos, new Dictionary<string, object?>
        {
            ["x-dead-letter-exchange"] = ExchangeMuertos,
            ["x-dead-letter-routing-key"] = ColaRecibosDlq
        }),
        new(ColaRecibosReintento, new Dictionary<string, object?>
        {
            ["x-message-ttl"] = (int)RetrasoReintento.TotalMilliseconds,
            ["x-dead-letter-exchange"] = ExchangePorDefecto,
            ["x-dead-letter-routing-key"] = ColaRecibos
        }),
        new(ColaRecibosDlq, new Dictionary<string, object?>())
    ];

    public static IReadOnlyList<Enlace> Enlaces { get; } =
    [
        new(ColaAuditoria, ExchangeVentas, ClaveVentaRealizada),
        new(ColaDlq, ExchangeMuertos, ColaDlq),
        new(ColaRecibos, ExchangeVentas, ClavePagoRegistrado),
        new(ColaRecibosDlq, ExchangeMuertos, ColaRecibosDlq)
    ];
}
