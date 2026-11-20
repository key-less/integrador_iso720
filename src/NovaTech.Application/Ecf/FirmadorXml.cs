using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography.Xml;
using System.Xml;
using System.Xml.Linq;
using NovaTech.Domain.Entities;

namespace NovaTech.Application.Ecf;

public sealed record ResultadoFirma(string Xml, string CodigoSeguridad, DateTime FechaFirma);

/// <summary>
/// Firma digital del e-CF: XMLDSig envuelta (la firma va dentro del propio documento), RSA con SHA-256.
/// Cualquier cambio posterior al XML, por pequeño que sea, invalida la firma.
/// </summary>
public sealed class FirmadorXml
{
    private readonly IProveedorCertificado _certificados;

    public FirmadorXml(IProveedorCertificado certificados)
    {
        _certificados = certificados;
    }

    /// <param name="documento">Comprobante sin firmar.</param>
    /// <param name="fechaFirma">Hora local dominicana de la firma; queda dentro del documento firmado.</param>
    public ResultadoFirma Firmar(XDocument documento, DateTime fechaFirma)
    {
        var copia = new XDocument(documento);
        copia.Root!.Add(new XElement("FechaHoraFirma", FormatoEcf.Texto(fechaFirma)));

        var xml = new XmlDocument { PreserveWhitespace = true };
        using (var lector = copia.CreateReader())
        {
            xml.Load(lector);
        }

        var certificado = _certificados.Obtener();
        using var clave = certificado.GetRSAPrivateKey()
            ?? throw new InvalidOperationException("El certificado de firma no tiene una clave privada RSA.");

        var firma = new SignedXml(xml) { SigningKey = clave };
        firma.SignedInfo!.SignatureMethod = SignedXml.XmlDsigRSASHA256Url;

        // Uri vacío = se firma el documento completo; la transformación "enveloped" excluye la propia firma del cálculo.
        var referencia = new Reference { Uri = string.Empty, DigestMethod = SignedXml.XmlDsigSHA256Url };
        referencia.AddTransform(new XmlDsigEnvelopedSignatureTransform());
        firma.AddReference(referencia);

        var infoClave = new KeyInfo();
        infoClave.AddClause(new KeyInfoX509Data(certificado));
        firma.KeyInfo = infoClave;

        firma.ComputeSignature();
        xml.DocumentElement!.AppendChild(xml.ImportNode(firma.GetXml(), deep: true));

        var valor = Convert.ToBase64String(firma.SignatureValue!);
        return new ResultadoFirma(xml.OuterXml, valor[..ComprobanteElectronico.LongitudCodigoSeguridad], fechaFirma);
    }

    /// <summary>Comprueba que el documento no fue alterado después de firmarse. No valida la cadena de confianza del certificado.</summary>
    public static bool Verificar(string xmlFirmado)
    {
        try
        {
            var xml = new XmlDocument { PreserveWhitespace = true };
            xml.LoadXml(xmlFirmado);

            if (xml.GetElementsByTagName("Signature", SignedXml.XmlDsigNamespaceUrl) is not { Count: 1 } nodos) return false;

            var firma = new SignedXml(xml);
            firma.LoadXml((XmlElement)nodos[0]!);

            var certificado = firma.KeyInfo.OfType<KeyInfoX509Data>()
                .SelectMany(d => d.Certificates?.OfType<X509Certificate2>() ?? [])
                .FirstOrDefault();

            return certificado is not null && firma.CheckSignature(certificado, verifySignatureOnly: true);
        }
        catch (Exception e) when (e is XmlException or System.Security.Cryptography.CryptographicException or FormatException)
        {
            return false;
        }
    }
}
