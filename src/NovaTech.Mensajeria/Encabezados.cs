using System.Globalization;
using System.Text;

namespace NovaTech.Mensajeria;

/// <summary>Encabezados AMQP propios de NovaTech y su lectura tolerante.</summary>
public static class Encabezados
{
    /// <summary>Tipo lógico del evento (<c>VentaRealizada</c>); permite enrutar o filtrar sin abrir el cuerpo.</summary>
    public const string Tipo = "x-tipo";

    /// <summary>Número de reintentos ya consumidos. Ausente equivale a 0 (primera entrega).</summary>
    public const string Intento = "x-intento";

    /// <summary>
    /// RabbitMQ entrega los textos de los encabezados como <c>byte[]</c> y los números con el tipo AMQP que tenga
    /// el valor (int, long, short, byte), así que la lectura acepta todas esas formas.
    /// </summary>
    public static int LeerIntento(IReadOnlyDictionary<string, object?>? encabezados)
    {
        if (encabezados is null || !encabezados.TryGetValue(Intento, out var valor) || valor is null) return 0;

        var intento = valor switch
        {
            int i => i,
            long l => (int)Math.Clamp(l, 0, int.MaxValue),
            short s => s,
            byte b => b,
            sbyte sb => sb,
            uint u => (int)Math.Min(u, int.MaxValue),
            string t when int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) => n,
            byte[] bytes when int.TryParse(Encoding.UTF8.GetString(bytes), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) => n,
            _ => 0
        };
        return Math.Max(intento, 0);
    }

    public static string? LeerTexto(IReadOnlyDictionary<string, object?>? encabezados, string nombre) =>
        encabezados is not null && encabezados.TryGetValue(nombre, out var valor)
            ? valor switch
            {
                null => null,
                string t => t,
                byte[] bytes => Encoding.UTF8.GetString(bytes),
                _ => Convert.ToString(valor, CultureInfo.InvariantCulture)
            }
            : null;

    /// <summary>Copia los encabezados de una entrega y fija <see cref="Intento"/> en el valor indicado.</summary>
    public static Dictionary<string, object?> ConIntento(IReadOnlyDictionary<string, object?>? originales, int intento)
    {
        var copia = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (originales is not null)
        {
            // x-death lo agrega RabbitMQ al hacer dead-letter; no se copia porque al republicar lo volvería a crecer
            // sin control. El conteo propio de reintentos vive en x-intento.
            foreach (var (clave, valor) in originales.Where(p => p.Key != "x-death")) copia[clave] = valor;
        }
        copia[Intento] = intento;
        return copia;
    }
}
