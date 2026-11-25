using System.Globalization;
using System.Net;
using System.Text;

namespace NovaTech.Worker.Correo;

public sealed record LineaCorreo(string Sku, string Producto, int Cantidad, decimal PrecioUnitario, decimal Descuento, decimal Importe);

/// <summary>Datos de la factura leídos de la base de datos para armar el correo.</summary>
public sealed record DatosCorreoVenta(
    Guid EventoId,
    string NumeroVenta,
    string NumeroFactura,
    string? Encf,
    DateTime FechaEmisionUtc,
    string ClienteNombre,
    string ClienteDocumento,
    string ClienteEmail,
    string MetodoPago,
    IReadOnlyList<LineaCorreo> Lineas,
    decimal SubTotal,
    decimal Descuento,
    decimal Itbis,
    decimal Total);

/// <summary>
/// Arma un correo MIME (.eml) con cuerpo HTML. Se abre con doble clic en Outlook o Thunderbird y también se lee en
/// el Bloc de notas: el cuerpo va en UTF-8 de 8 bits, sin base64, a propósito para la demostración.
/// </summary>
public static class ConstructorCorreoVenta
{
    private static readonly CultureInfo Formato = CultureInfo.InvariantCulture;

    public static string Asunto(DatosCorreoVenta datos) => $"Confirmación de su compra - Factura {datos.NumeroFactura}";

    public static string NombreArchivo(DatosCorreoVenta datos)
    {
        var numero = new string(datos.NumeroFactura.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_').ToArray());
        return $"{FechaDominicana.Desde(datos.FechaEmisionUtc):yyyyMMdd}-{numero}-{datos.EventoId:N}.eml";
    }

    public static string Construir(DatosCorreoVenta datos, string remitente)
    {
        var mime = new StringBuilder();
        mime.Append("From: ").Append(SinSaltos(remitente)).Append("\r\n");
        mime.Append("To: ").Append(SinSaltos(datos.ClienteEmail)).Append("\r\n");
        mime.Append("Subject: ").Append(CodificarEncabezado(Asunto(datos))).Append("\r\n");
        mime.Append("Date: ").Append(DateTime.UtcNow.ToString("r", Formato)).Append("\r\n");
        mime.Append("Message-ID: <").Append(datos.EventoId.ToString("N")).Append("@novatech.local>\r\n");
        mime.Append("X-NovaTech-EventoId: ").Append(datos.EventoId).Append("\r\n");
        // X-Unsent hace que Outlook lo abra como borrador listo para enviar; en la demo muestra el correo completo.
        mime.Append("X-Unsent: 1\r\n");
        mime.Append("MIME-Version: 1.0\r\n");
        mime.Append("Content-Type: text/html; charset=utf-8\r\n");
        mime.Append("Content-Transfer-Encoding: 8bit\r\n");
        mime.Append("\r\n");
        mime.Append(Html(datos).Replace("\n", "\r\n"));
        return mime.ToString();
    }

    public static string Html(DatosCorreoVenta datos)
    {
        static string E(string? texto) => WebUtility.HtmlEncode(texto ?? string.Empty);
        static string M(decimal monto) => monto.ToString("N2", Formato);

        var html = new StringBuilder();
        html.Append("<!DOCTYPE html>\n<html lang=\"es\">\n<head><meta charset=\"utf-8\"><title>").Append(E(Asunto(datos))).Append("</title></head>\n");
        html.Append("<body style=\"font-family:Segoe UI,Arial,sans-serif;color:#1f2937;\">\n");
        html.Append("<h2 style=\"color:#0d6efd;\">NovaTech Solutions</h2>\n");
        html.Append("<p>Estimado(a) ").Append(E(datos.ClienteNombre)).Append(":</p>\n");
        html.Append("<p>Gracias por su compra. Este es el detalle de su factura.</p>\n");
        html.Append("<table cellpadding=\"4\" style=\"border-collapse:collapse;\">\n");
        Fila(html, "Factura", E(datos.NumeroFactura));
        Fila(html, "e-NCF", E(datos.Encf ?? "Pendiente"));
        Fila(html, "Venta", E(datos.NumeroVenta));
        Fila(html, "Fecha", E(FechaDominicana.DesdeUtc(datos.FechaEmisionUtc).ToString("dd/MM/yyyy HH:mm", Formato)));
        Fila(html, "Cliente", $"{E(datos.ClienteNombre)} ({E(datos.ClienteDocumento)})");
        Fila(html, "Forma de pago", E(datos.MetodoPago));
        html.Append("</table>\n");

        html.Append("<table cellpadding=\"6\" border=\"1\" style=\"border-collapse:collapse;margin-top:12px;\">\n");
        html.Append("<thead><tr><th>SKU</th><th>Producto</th><th>Cantidad</th><th>Precio</th><th>Descuento</th><th>Importe</th></tr></thead>\n<tbody>\n");
        foreach (var l in datos.Lineas)
        {
            html.Append("<tr><td>").Append(E(l.Sku)).Append("</td><td>").Append(E(l.Producto))
                .Append("</td><td style=\"text-align:right\">").Append(l.Cantidad.ToString(Formato))
                .Append("</td><td style=\"text-align:right\">").Append(M(l.PrecioUnitario))
                .Append("</td><td style=\"text-align:right\">").Append(M(l.Descuento))
                .Append("</td><td style=\"text-align:right\">").Append(M(l.Importe)).Append("</td></tr>\n");
        }
        html.Append("</tbody>\n</table>\n");

        html.Append("<table cellpadding=\"4\" style=\"margin-top:12px;\">\n");
        Fila(html, "Descuento", M(datos.Descuento));
        Fila(html, "Subtotal", M(datos.SubTotal));
        Fila(html, "ITBIS", M(datos.Itbis));
        Fila(html, "Total", $"<strong>RD$ {M(datos.Total)}</strong>");
        html.Append("</table>\n");
        html.Append("<p style=\"color:#6b7280;font-size:12px;\">Correo generado automáticamente por NovaTech a partir del evento ")
            .Append(datos.EventoId).Append(". Simulación académica: no se envió a ningún servidor de correo.</p>\n");
        html.Append("</body>\n</html>\n");
        return html.ToString();
    }

    private static void Fila(StringBuilder html, string etiqueta, string valorHtml) =>
        html.Append("<tr><th style=\"text-align:left\">").Append(etiqueta).Append("</th><td>").Append(valorHtml).Append("</td></tr>\n");

    /// <summary>RFC 2047: los encabezados MIME solo admiten ASCII; el asunto con tildes va codificado en base64.</summary>
    private static string CodificarEncabezado(string texto) =>
        texto.All(c => c < 128) ? texto : $"=?utf-8?B?{Convert.ToBase64String(Encoding.UTF8.GetBytes(texto))}?=";

    /// <summary>Un salto de línea en un encabezado permitiría inyectar encabezados nuevos (p. ej. un Bcc).</summary>
    private static string SinSaltos(string texto) => texto.Replace("\r", string.Empty).Replace("\n", string.Empty);
}
