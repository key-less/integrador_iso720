using System.Text.Json.Serialization;

namespace NovaTech.Mensajeria.Eventos;

/// <summary>
/// Se publica cuando se registra un cobro nuevo sobre una cuenta por cobrar. El Worker lo usa para enviar al cliente
/// el recibo de ingreso por correo. Lleva los identificadores del cobro y lo que cambió (monto y saldo nuevo); el
/// detalle del recibo lo lee el consumidor de la base, igual que con <see cref="VentaRealizada"/>.
/// </summary>
/// <remarks>
/// Solo lo emite un cobro que se grabó: un reintento idempotente (misma <c>ClaveOperacion</c>) devuelve el recibo
/// existente y no genera otro evento. Las fechas viajan en UTC (ISO 8601 con <c>Z</c>).
/// </remarks>
public sealed record PagoRegistrado(
    [property: JsonPropertyOrder(-3)] Guid EventoId,
    DateTime OcurridoEn,
    int PagoId,
    string NumeroRecibo,
    int CuentaPorCobrarId,
    int FacturaId,
    string? NumeroFactura,
    int ClienteId,
    decimal Monto,
    decimal SaldoNuevo,
    string? MetodoPago,
    int? UsuarioId) : IEventoIntegracion
{
    public const string NombreTipo = nameof(PagoRegistrado);
    public const int VersionActual = 1;

    /// <summary>Fijo: el tipo identifica el contrato, no lo decide quien construye el evento.</summary>
    [JsonPropertyOrder(-2)]
    public string Tipo => NombreTipo;

    [JsonPropertyOrder(-1)]
    public int Version => VersionActual;

    [JsonIgnore]
    public string ClaveEnrutamiento => Topologia.ClavePagoRegistrado;
}
