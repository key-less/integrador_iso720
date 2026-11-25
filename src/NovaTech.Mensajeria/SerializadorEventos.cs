using System.Text.Json;
using NovaTech.Mensajeria.Eventos;

namespace NovaTech.Mensajeria;

/// <summary>El contenido del mensaje no se puede interpretar (JSON roto, campos faltantes o tipo equivocado).</summary>
/// <remarks>Es un error permanente: reintentar no lo arregla, así que el mensaje va directo a la DLQ.</remarks>
public sealed class EventoInvalidoException : Exception
{
    public EventoInvalidoException(string mensaje, Exception? causa = null) : base(mensaje, causa) { }
}

/// <summary>
/// Serialización única de los eventos: JSON camelCase con las fechas en ISO 8601, igual para quien publica y para quien consume.
/// </summary>
public static class SerializadorEventos
{
    public static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web)
    {
        // Un número que llega como texto ("total": "11800") es un error del productor, no algo que se adivina.
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.Strict
    };

    /// <summary>Campos que el enunciado exige en <see cref="VentaRealizada"/>, más el identificador del evento.</summary>
    private static readonly string[] CamposObligatoriosVenta = ["eventoId", "ventaId", "clienteId", "fecha", "total"];

    /// <summary>
    /// Campos de <see cref="PagoRegistrado"/> sin los que el recibo no se puede armar. Un campo ausente es un evento
    /// roto (poison), no un valor por defecto: un <c>saldoNuevo</c> de 0 es un valor posible y no debe inventarse.
    /// </summary>
    private static readonly string[] CamposObligatoriosPago =
        ["eventoId", "pagoId", "numeroRecibo", "cuentaPorCobrarId", "facturaId", "clienteId", "monto", "saldoNuevo"];

    /// <summary>Serializa con el tipo concreto del evento (no con la interfaz, que perdería sus campos).</summary>
    public static string SerializarTexto(IEventoIntegracion evento) => JsonSerializer.Serialize(evento, evento.GetType(), Opciones);

    public static VentaRealizada DeserializarVentaRealizada(ReadOnlySpan<byte> cuerpo) =>
        Deserializar<VentaRealizada>(cuerpo, VentaRealizada.NombreTipo, CamposObligatoriosVenta, ValidarVenta);

    public static PagoRegistrado DeserializarPagoRegistrado(ReadOnlySpan<byte> cuerpo) =>
        Deserializar<PagoRegistrado>(cuerpo, PagoRegistrado.NombreTipo, CamposObligatoriosPago, ValidarPago);

    private static T Deserializar<T>(ReadOnlySpan<byte> cuerpo, string nombreTipo, string[] camposObligatorios, Action<T> validar)
        where T : class, IEventoIntegracion
    {
        T? evento;
        try
        {
            using var documento = JsonDocument.Parse(cuerpo.ToArray());
            if (documento.RootElement.ValueKind != JsonValueKind.Object) throw new EventoInvalidoException("El mensaje no es un objeto JSON.");

            if (documento.RootElement.TryGetProperty("tipo", out var tipo) && tipo.ValueKind == JsonValueKind.String
                && tipo.GetString() != nombreTipo)
            {
                throw new EventoInvalidoException($"Se esperaba un evento {nombreTipo} y llegó {tipo.GetString()}.");
            }

            // Un campo ausente llegaría con su valor por defecto, y para "total" el 0 es un valor posible: sin esta
            // comprobación el evento incompleto se aceptaba como una venta de RD$ 0.00.
            var faltantes = camposObligatorios
                .Where(campo => !documento.RootElement.EnumerateObject().Any(p => string.Equals(p.Name, campo, StringComparison.OrdinalIgnoreCase)))
                .ToList();
            if (faltantes.Count > 0)
            {
                throw new EventoInvalidoException($"Al evento {nombreTipo} le faltan campos obligatorios: {string.Join(", ", faltantes)}.");
            }

            evento = documento.RootElement.Deserialize<T>(Opciones);
        }
        catch (JsonException e)
        {
            throw new EventoInvalidoException($"El mensaje no es un JSON válido de {nombreTipo}: {e.Message}", e);
        }

        if (evento is null) throw new EventoInvalidoException("El mensaje está vacío.");
        validar(evento);
        return evento;
    }

    /// <summary>Un campo ausente en el JSON llega con su valor por defecto; aquí se distingue de un dato real.</summary>
    private static void ValidarVenta(VentaRealizada evento)
    {
        var faltantes = new List<string>();
        if (evento.EventoId == Guid.Empty) faltantes.Add("eventoId");
        if (evento.VentaId <= 0) faltantes.Add("ventaId");
        if (evento.ClienteId <= 0) faltantes.Add("clienteId");
        if (evento.Fecha == default) faltantes.Add("fecha");
        if (evento.Total < 0) faltantes.Add("total (negativo)");

        LanzarSiHay(VentaRealizada.NombreTipo, faltantes);
    }

    private static void ValidarPago(PagoRegistrado evento)
    {
        var faltantes = new List<string>();
        if (evento.EventoId == Guid.Empty) faltantes.Add("eventoId");
        if (evento.PagoId <= 0) faltantes.Add("pagoId");
        if (string.IsNullOrWhiteSpace(evento.NumeroRecibo)) faltantes.Add("numeroRecibo");
        if (evento.CuentaPorCobrarId <= 0) faltantes.Add("cuentaPorCobrarId");
        if (evento.FacturaId <= 0) faltantes.Add("facturaId");
        if (evento.ClienteId <= 0) faltantes.Add("clienteId");
        if (evento.Monto <= 0) faltantes.Add("monto (debe ser mayor a 0)");
        if (evento.SaldoNuevo < 0) faltantes.Add("saldoNuevo (negativo)");

        LanzarSiHay(PagoRegistrado.NombreTipo, faltantes);
    }

    private static void LanzarSiHay(string nombreTipo, List<string> faltantes)
    {
        if (faltantes.Count > 0)
        {
            throw new EventoInvalidoException($"Al evento {nombreTipo} le faltan campos o tienen valores inválidos: {string.Join(", ", faltantes)}.");
        }
    }
}
