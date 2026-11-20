using System.Globalization;
using System.Xml.Linq;
using Microsoft.Extensions.Options;
using NovaTech.Application.Options;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;

namespace NovaTech.Application.Ecf;

/// <summary>Lo que se envía a la DGII: el e-CF firmado o, en consumo bajo el umbral, su resumen firmado.</summary>
public sealed record SolicitudEnvio(TipoEcf Tipo, string ENcf, string XmlFirmado, bool EsResumen);

public sealed record RespuestaDgii(EstadoDgii Estado, string? TrackId, string Mensaje);

/// <summary>
/// Puerta de salida hacia la DGII. La aplicación solo conoce esta interfaz: cambiar el emisor simulado
/// por uno que hable con los servicios reales no toca la facturación.
/// </summary>
public interface IEmisorEcf
{
    Task<RespuestaDgii> EnviarAsync(SolicitudEnvio solicitud, CancellationToken cancelacion = default);
}

/// <summary>
/// Sustituto local de los servicios de recepción de la DGII. Aplica las comprobaciones que haría un receptor
/// real sobre lo que recibe (firma, emisor, numeración y cuadre de totales) y responde de inmediato.
/// </summary>
public sealed class EmisorEcfSimulado : IEmisorEcf
{
    public const string Leyenda = "Ambiente de simulación";

    private readonly EcfOptions _opciones;

    public EmisorEcfSimulado(IOptions<EcfOptions> opciones)
    {
        _opciones = opciones.Value;
    }

    public Task<RespuestaDgii> EnviarAsync(SolicitudEnvio solicitud, CancellationToken cancelacion = default)
    {
        var motivo = _opciones.Simulador.ForzarRechazo
            ? "Rechazo forzado por configuración (Ecf:Simulador:ForzarRechazo)."
            : Revisar(solicitud);

        var respuesta = motivo is null
            // La DGII no entrega identificador de seguimiento para los resúmenes de consumo.
            ? new RespuestaDgii(EstadoDgii.Aceptado, solicitud.EsResumen ? null : Guid.NewGuid().ToString("N"), $"Aceptado. {Leyenda}.")
            : new RespuestaDgii(EstadoDgii.Rechazado, null, motivo);

        return Task.FromResult(respuesta);
    }

    private string? Revisar(SolicitudEnvio s)
    {
        if (!FirmadorXml.Verificar(s.XmlFirmado)) return "La firma digital no es válida o el documento fue alterado.";

        XElement raiz;
        try
        {
            raiz = XDocument.Parse(s.XmlFirmado).Root!;
        }
        catch (System.Xml.XmlException)
        {
            return "El documento no es XML válido.";
        }

        if (raiz.Name.LocalName != (s.EsResumen ? "RFCE" : "ECF")) return "El tipo de documento no corresponde al servicio de recepción.";

        var encabezado = raiz.Element("Encabezado");
        var eNcf = encabezado?.Element("IdDoc")?.Element("eNCF")?.Value;
        if (eNcf is not { Length: ComprobanteElectronico.LongitudENcf } || eNcf != s.ENcf || !eNcf.StartsWith(FormatoEcf.ClaveSecuencia(s.Tipo), StringComparison.Ordinal))
        {
            return "El e-NCF no tiene el formato del tipo de comprobante.";
        }

        if (encabezado?.Element("Emisor")?.Element("RNCEmisor")?.Value != _opciones.Emisor.Rnc)
        {
            return "El RNC del emisor no coincide con el del certificado autorizado.";
        }

        var totales = encabezado.Element("Totales");
        if (!Monto(totales, "MontoGravadoTotal", out var gravado) || !Monto(totales, "TotalITBIS", out var itbis) || !Monto(totales, "MontoTotal", out var total))
        {
            return "Faltan los totales del comprobante.";
        }

        return gravado + itbis == total ? null : "Los totales no cuadran: monto gravado más ITBIS debe ser igual al monto total.";
    }

    private static bool Monto(XElement? totales, string nombre, out decimal valor) =>
        decimal.TryParse(totales?.Element(nombre)?.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out valor);
}
