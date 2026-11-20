using NovaTech.Domain.Enums;
using QRCoder;

namespace NovaTech.Application.Ecf;

/// <summary>Datos del timbre de un e-CF: lo que la DGII pide para consultarlo desde el código QR.</summary>
public sealed record DatosTimbre(
    string RncEmisor,
    string DocumentoComprador,
    string ENcf,
    DateOnly FechaEmision,
    decimal MontoTotal,
    DateTime FechaFirma,
    string CodigoSeguridad,
    bool EsResumen);

/// <summary>
/// Código QR de la representación impresa. Contiene la dirección de consulta de timbre de la DGII,
/// con la que cualquiera puede comprobar si el comprobante es auténtico.
/// </summary>
public static class GeneradorQr
{
    public const string UrlTimbre = "https://ecf.dgii.gov.do/ecf/ConsultaTimbre";
    public const string UrlTimbreConsumo = "https://fc.dgii.gov.do/eCF/ConsultaTimbreFC";

    private const int PixelesPorModulo = 6;

    public static string UrlConsulta(DatosTimbre t)
    {
        // Las facturas de consumo informadas por resumen se consultan en otro servicio, con menos datos.
        var parametros = t.EsResumen
            ? new (string, string)[]
            {
                ("RncEmisor", t.RncEmisor),
                ("ENCF", t.ENcf),
                ("MontoTotal", FormatoEcf.Monto(t.MontoTotal)),
                ("CodigoSeguridad", t.CodigoSeguridad)
            }
            :
            [
                ("RncEmisor", t.RncEmisor),
                ("RncComprador", t.DocumentoComprador),
                ("ENCF", t.ENcf),
                ("FechaEmision", FormatoEcf.Texto(t.FechaEmision)),
                ("MontoTotal", FormatoEcf.Monto(t.MontoTotal)),
                ("FechaFirma", FormatoEcf.Texto(t.FechaFirma)),
                ("CodigoSeguridad", t.CodigoSeguridad)
            ];

        var consulta = string.Join("&", parametros.Select(p => $"{p.Item1}={Uri.EscapeDataString(p.Item2)}"));
        return $"{(t.EsResumen ? UrlTimbreConsumo : UrlTimbre)}?{consulta}";
    }

    public static byte[] Png(string contenido)
    {
        using var generador = new QRCodeGenerator();
        using var datos = generador.CreateQrCode(contenido, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(datos).GetGraphic(PixelesPorModulo);
    }

    public static string PngComoDataUri(string contenido) => "data:image/png;base64," + Convert.ToBase64String(Png(contenido));

    public static bool UsaResumen(TipoEcf tipo, decimal montoTotal, decimal umbral) =>
        tipo == TipoEcf.Consumo && montoTotal < umbral;
}
