using System.Globalization;
using System.Xml.Linq;
using NovaTech.Domain.Enums;

namespace NovaTech.Application.Ecf;

/// <summary>
/// Da forma de XML a un comprobante siguiendo el "Formato Comprobante Fiscal Electrónico (e-CF) v1.0" de la DGII.
/// Es una función pura: los mismos datos producen siempre el mismo documento. La firma se agrega después.
/// </summary>
public static class GeneradorXmlEcf
{
    private const string Version = "1.0";
    private const string TipoIngresoOperacional = "01";
    private const int PagoContado = 1;
    private const int PagoCredito = 2;
    private const int Gravado18 = 1; // IndicadorFacturacion: 1 = gravado con la tasa ITBIS1 (18 %)
    private const int Bien = 1;      // IndicadorBienoServicio

    public static XDocument Generar(DatosEcf d)
    {
        var idDoc = new XElement("IdDoc",
            new XElement("TipoeCF", (int)d.Tipo),
            new XElement("eNCF", d.ENcf),
            // Las facturas de consumo y las notas de crédito no llevan vencimiento de secuencia.
            d.Tipo == TipoEcf.CreditoFiscal ? new XElement("FechaVencimientoSecuencia", FormatoEcf.Texto(d.VencimientoSecuencia)) : null,
            // 0: los precios de las líneas no incluyen ITBIS.
            new XElement("IndicadorMontoGravado", 0),
            new XElement("TipoIngresos", TipoIngresoOperacional),
            new XElement("TipoPago", d.EsCredito ? PagoCredito : PagoContado),
            d.EsCredito && d.FechaLimitePago is { } limite ? new XElement("FechaLimitePago", FormatoEcf.Texto(limite)) : null);

        var encabezado = new XElement("Encabezado",
            new XElement("Version", Version),
            idDoc,
            Emisor(d),
            Comprador(d),
            Totales(d));

        var raiz = new XElement("ECF",
            encabezado,
            new XElement("DetallesItems", d.Lineas.Select(Item)),
            d.Referencia is { } r
                ? new XElement("InformacionReferencia",
                    new XElement("NCFModificado", r.NcfModificado),
                    new XElement("FechaNCFModificado", FormatoEcf.Texto(r.FechaNcfModificado)),
                    new XElement("CodigoModificacion", r.CodigoModificacion),
                    new XElement("RazonModificacion", r.Razon))
                : null);

        return new XDocument(new XDeclaration("1.0", "utf-8", null), raiz);
    }

    /// <summary>
    /// Resumen de Factura de Consumo Electrónica (RFCE): lo único que recibe la DGII de una factura de consumo
    /// bajo el umbral. Lleva el código de seguridad del e-CF completo, que es lo que los enlaza.
    /// </summary>
    public static XDocument GenerarResumen(DatosEcf d, string codigoSeguridad) => GenerarResumen(Generar(d), codigoSeguridad);

    /// <summary>Deriva el resumen del e-CF ya emitido, de modo que ambos digan exactamente lo mismo.</summary>
    public static XDocument GenerarResumen(XDocument ecf, string codigoSeguridad)
    {
        var origen = ecf.Root!.Element("Encabezado")!;
        var idDoc = origen.Element("IdDoc")!;
        var emisor = origen.Element("Emisor")!;
        var comprador = origen.Element("Comprador")!;

        var encabezado = new XElement("Encabezado",
            new XElement("Version", Version),
            new XElement("IdDoc", Copiar(idDoc, "TipoeCF", "eNCF", "TipoIngresos", "TipoPago")),
            new XElement("Emisor", Copiar(emisor, "RNCEmisor", "RazonSocialEmisor", "FechaEmision")),
            new XElement("Comprador", Copiar(comprador, "RNCComprador", "IdentificadorExtranjero", "RazonSocialComprador")),
            new XElement(origen.Element("Totales")!),
            new XElement("CodigoSeguridadeCF", codigoSeguridad));

        return new XDocument(new XDeclaration("1.0", "utf-8", null), new XElement("RFCE", encabezado));
    }

    private static IEnumerable<XElement> Copiar(XElement origen, params string[] nombres) =>
        nombres.Select(n => origen.Element(n)).Where(e => e is not null).Select(e => new XElement(e!));

    private static XElement Emisor(DatosEcf d) => new("Emisor",
        new XElement("RNCEmisor", d.Emisor.Rnc),
        new XElement("RazonSocialEmisor", d.Emisor.RazonSocial),
        new XElement("NombreComercial", d.Emisor.NombreComercial),
        new XElement("DireccionEmisor", d.Emisor.Direccion),
        new XElement("FechaEmision", FormatoEcf.Texto(d.FechaEmision)));

    // Defecto de la auditoría de la Parte 3: el pasaporte de un cliente extranjero viajaba como RNCComprador,
    // un campo que la DGII valida como RNC o cédula (9 u 11 dígitos), y el comprobante se habría rechazado.
    private static XElement Comprador(DatosEcf d) => new("Comprador",
        d.Comprador.EsExtranjero
            ? new XElement("IdentificadorExtranjero", d.Comprador.Documento)
            : new XElement("RNCComprador", d.Comprador.Documento),
        new XElement("RazonSocialComprador", d.Comprador.Nombre),
        string.IsNullOrWhiteSpace(d.Comprador.Direccion) ? null : new XElement("DireccionComprador", d.Comprador.Direccion));

    private static XElement Totales(DatosEcf d) => new("Totales",
        new XElement("MontoGravadoTotal", FormatoEcf.Monto(d.MontoGravado)),
        new XElement("MontoGravadoI1", FormatoEcf.Monto(d.MontoGravado)),
        new XElement("ITBIS1", (d.TasaItbis * 100m).ToString("0.##", CultureInfo.InvariantCulture)),
        new XElement("TotalITBIS", FormatoEcf.Monto(d.TotalItbis)),
        new XElement("TotalITBIS1", FormatoEcf.Monto(d.TotalItbis)),
        new XElement("MontoTotal", FormatoEcf.Monto(d.MontoTotal)));

    private static XElement Item(LineaEcf l) => new("Item",
        new XElement("NumeroLinea", l.Numero),
        new XElement("IndicadorFacturacion", Gravado18),
        new XElement("NombreItem", l.Descripcion),
        new XElement("IndicadorBienoServicio", Bien),
        new XElement("CantidadItem", l.Cantidad),
        new XElement("PrecioUnitarioItem", FormatoEcf.Monto(l.PrecioUnitario)),
        l.DescuentoMonto > 0 ? new XElement("DescuentoMonto", FormatoEcf.Monto(l.DescuentoMonto)) : null,
        new XElement("MontoItem", FormatoEcf.Monto(l.Monto)));
}
