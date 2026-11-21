using System.Text.Json.Serialization;

namespace NovaTech.Mensajeria.Eventos;

/// <summary>
/// Se publica cuando una venta queda facturada (emisión de prefactura, emisión directa o API). Lleva lo mínimo que
/// pide el enunciado (<c>ventaId, clienteId, fecha, total</c>) más los datos de identificación del documento
/// fiscal, para que un consumidor pueda actuar sin consultar la base en el caso común.
/// </summary>
/// <remarks>Las fechas viajan en UTC (ISO 8601 con <c>Z</c>).</remarks>
public sealed record VentaRealizada(
    [property: JsonPropertyOrder(-3)] Guid EventoId,
    DateTime OcurridoEn,
    int VentaId,
    int ClienteId,
    DateTime Fecha,
    decimal Total,
    string? NumeroVenta,
    string? NumeroFactura,
    string? Encf,
    string? MetodoPago,
    int UsuarioId) : IEventoIntegracion
{
    public const string NombreTipo = nameof(VentaRealizada);
    public const int VersionActual = 1;

    /// <summary>Fijo: el tipo identifica el contrato, no lo decide quien construye el evento.</summary>
    [JsonPropertyOrder(-2)]
    public string Tipo => NombreTipo;

    [JsonPropertyOrder(-1)]
    public int Version => VersionActual;

    [JsonIgnore]
    public string ClaveEnrutamiento => Topologia.ClaveVentaRealizada;
}
