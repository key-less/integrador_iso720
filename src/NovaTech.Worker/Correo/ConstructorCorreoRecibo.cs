using System.Globalization;
using System.Net;
using System.Text;

namespace NovaTech.Worker.Correo;

/// <summary>Datos del recibo de ingreso leídos de la base de datos para armar el correo.</summary>
public sealed record DatosCorreoRecibo(
    Guid EventoId,
    string NumeroRecibo,
    DateTime FechaUtc,
    string ClienteNombre,
    string ClienteDocumento,
    string ClienteEmail,
    string NumeroFactura,
    string? Encf,
    decimal MontoFactura,
    decimal SaldoAnterior,
    decimal Monto,
    decimal SaldoNuevo,
    string MetodoPago,
    string? Referencia,
    string Cajero);

/// <summary>
/// Arma el correo MIME (.eml) con el recibo de ingreso, con el mismo formato que <see cref="ConstructorCorreoVenta"/>:
/// HTML en UTF-8 de 8 bits, legible también en el Bloc de notas.
/// </summary>
public static class ConstructorCorreoRecibo
{
    private static readonly CultureInfo Formato = CultureInfo.InvariantCulture;

    public static string Asunto(DatosCorreoRecibo datos) => $"Recibo de ingreso {datos.NumeroRecibo} - Factura {datos.NumeroFactura}";

    public static string NombreArchivo(DatosCorreoRecibo datos)
    {
        var numero = new string(datos.NumeroRecibo.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_').ToArray());
        return $"recibo-{FechaDominicana.Desde(datos.FechaUtc):yyyyMMdd}-{numero}-{datos.EventoId:N}.eml";
    }

    public static string Construir(DatosCorreoRecibo datos, string remitente)
    {
        var mime = new StringBuilder();
        mime.Append("From: ").Append(SinSaltos(remitente)).Append("\r\n");
        mime.Append("To: ").Append(SinSaltos(datos.ClienteEmail)).Append("\r\n");
        mime.Append("Subject: ").Append(CodificarEncabezado(Asunto(datos))).Append("\r\n");
        mime.Append("Date: ").Append(DateTime.UtcNow.ToString("r", Formato)).Append("\r\n");
        mime.Append("Message-ID: <").Append(datos.EventoId.ToString("N")).Append("@novatech.local>\r\n");
        mime.Append("X-NovaTech-EventoId: ").Append(datos.EventoId).Append("\r\n");
        mime.Append("X-Unsent: 1\r\n");
        mime.Append("MIME-Version: 1.0\r\n");
        mime.Append("Content-Type: text/html; charset=utf-8\r\n");
        mime.Append("Content-Transfer-Encoding: 8bit\r\n");
        mime.Append("\r\n");
        mime.Append(Html(datos).Replace("\n", "\r\n"));
        return mime.ToString();
    }

    public static string Html(DatosCorreoRecibo datos)
    {
        static string E(string? texto) => WebUtility.HtmlEncode(texto ?? string.Empty);
        static string M(decimal monto) => monto.ToString("N2", Formato);

        var html = new StringBuilder();
        html.Append("<!DOCTYPE html>\n<html lang=\"es\">\n<head><meta charset=\"utf-8\"><title>").Append(E(Asunto(datos))).Append("</title></head>\n");
        html.Append("<body style=\"font-family:Segoe UI,Arial,sans-serif;color:#1f2937;\">\n");
        html.Append("<h2 style=\"color:#0d6efd;\">NovaTech Solutions</h2>\n");
        html.Append("<p>Estimado(a) ").Append(E(datos.ClienteNombre)).Append(":</p>\n");
        html.Append("<p>Hemos registrado su pago. Este es su recibo de ingreso.</p>\n");
        html.Append("<table cellpadding=\"4\" style=\"border-collapse:collapse;\">\n");
        Fila(html, "Recibo", E(datos.NumeroRecibo));
        Fila(html, "Fecha", E(FechaDominicana.DesdeUtc(datos.FechaUtc).ToString("dd/MM/yyyy HH:mm", Formato)));
        Fila(html, "Cliente", $"{E(datos.ClienteNombre)} ({E(datos.ClienteDocumento)})");
        Fila(html, "Factura", E(datos.NumeroFactura));
        Fila(html, "e-NCF", E(datos.Encf ?? "Pendiente"));
        Fila(html, "Forma de pago", E(datos.MetodoPago));
        if (!string.IsNullOrWhiteSpace(datos.Referencia)) Fila(html, "Referencia", E(datos.Referencia));
        Fila(html, "Recibido por", E(datos.Cajero));
        html.Append("</table>\n");

        html.Append("<table cellpadding=\"6\" border=\"1\" style=\"border-collapse:collapse;margin-top:12px;\">\n<tbody>\n");
        Cifra(html, "Monto de la factura", M(datos.MontoFactura));
        Cifra(html, "Saldo anterior", M(datos.SaldoAnterior));
        Cifra(html, "Pago recibido", $"<strong>RD$ {M(datos.Monto)}</strong>");
        Cifra(html, "Saldo pendiente", M(datos.SaldoNuevo));
        html.Append("</tbody>\n</table>\n");
        html.Append(datos.SaldoNuevo == 0
            ? "<p><strong>Su cuenta quedó saldada. Gracias por su pago.</strong></p>\n"
            : "<p>Le recordamos que su factura mantiene un saldo pendiente.</p>\n");

        html.Append("<p style=\"color:#6b7280;font-size:12px;\">Correo generado automáticamente por NovaTech a partir del evento ")
            .Append(datos.EventoId).Append(". Simulación académica: no se envió a ningún servidor de correo.</p>\n");
        html.Append("</body>\n</html>\n");
        return html.ToString();
    }

    private static void Fila(StringBuilder html, string etiqueta, string valorHtml) =>
        html.Append("<tr><th style=\"text-align:left\">").Append(etiqueta).Append("</th><td>").Append(valorHtml).Append("</td></tr>\n");

    private static void Cifra(StringBuilder html, string etiqueta, string valorHtml) =>
        html.Append("<tr><th style=\"text-align:left\">").Append(etiqueta).Append("</th><td style=\"text-align:right\">").Append(valorHtml).Append("</td></tr>\n");

    /// <summary>RFC 2047: los encabezados MIME solo admiten ASCII; el asunto con tildes va codificado en base64.</summary>
    private static string CodificarEncabezado(string texto) =>
        texto.All(c => c < 128) ? texto : $"=?utf-8?B?{Convert.ToBase64String(Encoding.UTF8.GetBytes(texto))}?=";

    /// <summary>Un salto de línea en un encabezado permitiría inyectar encabezados nuevos (p. ej. un Bcc).</summary>
    private static string SinSaltos(string texto) => texto.Replace("\r", string.Empty).Replace("\n", string.Empty);
}
