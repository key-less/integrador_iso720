using System.Xml.Linq;
using NovaTech.Application.Ecf;
using NovaTech.Application.Options;
using NovaTech.Domain.Enums;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Ecf;

public class MotorEcfTests
{
    private static readonly EcfOptions Opciones = ServiciosPrueba.OpcionesEcf();

    private static DatosEcf Datos(TipoEcf tipo = TipoEcf.CreditoFiscal, bool credito = false, ReferenciaEcf? referencia = null) => new(
        tipo,
        FormatoEcf.ENcf(tipo, 7),
        new DateOnly(2027, 12, 31),
        new DatosEmisor(Opciones.Emisor.Rnc, Opciones.Emisor.RazonSocial, Opciones.Emisor.NombreComercial, Opciones.Emisor.Direccion),
        new DatosComprador("130000001", "Cliente Uno SRL", "Av. Lope de Vega 29"),
        new DateOnly(2026, 11, 10),
        credito,
        credito ? new DateOnly(2026, 12, 10) : null,
        [new LineaEcf(1, "Laptop", 2, 100m, 20m, 180m), new LineaEcf(2, "Mouse", 1, 20m, 0m, 20m)],
        MontoGravado: 200m,
        TasaItbis: 0.18m,
        TotalItbis: 36m,
        MontoTotal: 236m,
        referencia);

    private static string? Valor(XDocument xml, params string[] ruta) =>
        ruta.Aggregate<string, XElement?>(xml.Root, (nodo, nombre) => nodo?.Element(nombre))?.Value;

    // ---- e-NCF ---------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(TipoEcf.CreditoFiscal, 1, "E310000000001")]
    [InlineData(TipoEcf.Consumo, 42, "E320000000042")]
    [InlineData(TipoEcf.NotaCredito, 9_999_999_999, "E349999999999")]
    public void ENcf_TieneLetraTipoYSecuencialDe10Digitos(TipoEcf tipo, long secuencial, string esperado)
    {
        FormatoEcf.ENcf(tipo, secuencial).Should().Be(esperado).And.HaveLength(13);
    }

    // ---- XML -----------------------------------------------------------------------------------------------

    [Fact]
    public void Xml_CreditoFiscal_LlevaEncabezadoEmisorCompradorYTotales()
    {
        var xml = GeneradorXmlEcf.Generar(Datos());

        xml.Root!.Name.LocalName.Should().Be("ECF");
        Valor(xml, "Encabezado", "IdDoc", "TipoeCF").Should().Be("31");
        Valor(xml, "Encabezado", "IdDoc", "eNCF").Should().Be("E310000000007");
        Valor(xml, "Encabezado", "IdDoc", "FechaVencimientoSecuencia").Should().Be("31-12-2027");
        Valor(xml, "Encabezado", "IdDoc", "TipoPago").Should().Be("1");
        Valor(xml, "Encabezado", "Emisor", "RNCEmisor").Should().Be(Opciones.Emisor.Rnc);
        Valor(xml, "Encabezado", "Emisor", "FechaEmision").Should().Be("10-11-2026");
        Valor(xml, "Encabezado", "Comprador", "RNCComprador").Should().Be("130000001");
        Valor(xml, "Encabezado", "Totales", "MontoGravadoTotal").Should().Be("200.00");
        Valor(xml, "Encabezado", "Totales", "ITBIS1").Should().Be("18");
        Valor(xml, "Encabezado", "Totales", "TotalITBIS").Should().Be("36.00");
        Valor(xml, "Encabezado", "Totales", "MontoTotal").Should().Be("236.00");
    }

    [Fact]
    public void Xml_Detalle_UnaLineaPorProductoConDescuentoSoloSiExiste()
    {
        var items = GeneradorXmlEcf.Generar(Datos()).Root!.Element("DetallesItems")!.Elements("Item").ToList();

        items.Should().HaveCount(2);
        items[0].Element("NumeroLinea")!.Value.Should().Be("1");
        items[0].Element("CantidadItem")!.Value.Should().Be("2");
        items[0].Element("PrecioUnitarioItem")!.Value.Should().Be("100.00");
        items[0].Element("DescuentoMonto")!.Value.Should().Be("20.00");
        items[0].Element("MontoItem")!.Value.Should().Be("180.00");
        items[1].Element("DescuentoMonto").Should().BeNull();
    }

    [Fact]
    public void Xml_VentaACredito_IndicaTipoDePago2YFechaLimite()
    {
        var xml = GeneradorXmlEcf.Generar(Datos(credito: true));

        Valor(xml, "Encabezado", "IdDoc", "TipoPago").Should().Be("2");
        Valor(xml, "Encabezado", "IdDoc", "FechaLimitePago").Should().Be("10-12-2026");
    }

    [Fact]
    public void Xml_Consumo_NoLlevaVencimientoDeSecuencia()
    {
        var xml = GeneradorXmlEcf.Generar(Datos(TipoEcf.Consumo));

        Valor(xml, "Encabezado", "IdDoc", "TipoeCF").Should().Be("32");
        xml.Root!.Element("Encabezado")!.Element("IdDoc")!.Element("FechaVencimientoSecuencia").Should().BeNull();
    }

    [Fact]
    public void Xml_NotaDeCredito_ReferenciaElComprobanteQueModifica()
    {
        var referencia = new ReferenciaEcf("E310000000003", new DateOnly(2026, 11, 1), ReferenciaEcf.AnulaTotal, "Devolución de mercancía");

        var xml = GeneradorXmlEcf.Generar(Datos(TipoEcf.NotaCredito, referencia: referencia));

        Valor(xml, "InformacionReferencia", "NCFModificado").Should().Be("E310000000003");
        Valor(xml, "InformacionReferencia", "FechaNCFModificado").Should().Be("01-11-2026");
        Valor(xml, "InformacionReferencia", "CodigoModificacion").Should().Be("1");
        Valor(xml, "InformacionReferencia", "RazonModificacion").Should().Be("Devolución de mercancía");
    }

    [Fact]
    public void Xml_SinReferencia_NoIncluyeElBloque()
    {
        GeneradorXmlEcf.Generar(Datos()).Root!.Element("InformacionReferencia").Should().BeNull();
    }

    [Fact]
    public void Resumen_LlevaTotalesYElCodigoDeSeguridadDelComprobanteCompleto()
    {
        var xml = GeneradorXmlEcf.GenerarResumen(Datos(TipoEcf.Consumo), "AbC123");

        xml.Root!.Name.LocalName.Should().Be("RFCE");
        Valor(xml, "Encabezado", "IdDoc", "eNCF").Should().Be("E320000000007");
        Valor(xml, "Encabezado", "Totales", "MontoTotal").Should().Be("236.00");
        Valor(xml, "Encabezado", "CodigoSeguridadeCF").Should().Be("AbC123");
        xml.Root.Element("DetallesItems").Should().BeNull("el resumen no lleva el detalle de productos");
    }

    // ---- Firma ---------------------------------------------------------------------------------------------

    [Fact]
    public void Firma_DocumentoFirmado_SeVerifica()
    {
        var firmado = ServiciosPrueba.Firmador().Firmar(GeneradorXmlEcf.Generar(Datos()), new DateTime(2026, 11, 10, 14, 32, 5));

        FirmadorXml.Verificar(firmado.Xml).Should().BeTrue();
        firmado.Xml.Should().Contain("<FechaHoraFirma>10-11-2026 14:32:05</FechaHoraFirma>");
        firmado.Xml.Should().Contain("rsa-sha256");
    }

    [Fact]
    public void Firma_CodigoDeSeguridad_SonLosPrimeros6CaracteresDelSignatureValue()
    {
        var firmado = ServiciosPrueba.Firmador().Firmar(GeneradorXmlEcf.Generar(Datos()), DateTime.Now);

        XNamespace ds = "http://www.w3.org/2000/09/xmldsig#";
        var valor = XDocument.Parse(firmado.Xml).Descendants(ds + "SignatureValue").Single().Value;

        firmado.CodigoSeguridad.Should().HaveLength(6).And.Be(valor[..6]);
    }

    [Fact]
    public void Firma_DocumentoAlterado_YaNoSeVerifica()
    {
        var firmado = ServiciosPrueba.Firmador().Firmar(GeneradorXmlEcf.Generar(Datos()), DateTime.Now);

        var alterado = firmado.Xml.Replace("<MontoTotal>236.00</MontoTotal>", "<MontoTotal>1.00</MontoTotal>");

        alterado.Should().NotBe(firmado.Xml);
        FirmadorXml.Verificar(alterado).Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("no es xml")]
    [InlineData("<ECF><Encabezado /></ECF>")]
    public void Firma_DocumentoSinFirmaOInvalido_NoSeVerifica(string xml)
    {
        FirmadorXml.Verificar(xml).Should().BeFalse();
    }

    [Fact]
    public void Certificado_SinArchivoNiPermisoDeGenerar_FallaSinRevelarLaPassword()
    {
        var opciones = new EcfOptions { Certificado = new CertificadoOptions { Ruta = "no-existe.pfx", Password = "S3creta!", GenerarSiFalta = false } };
        using var proveedor = new ProveedorCertificado(Microsoft.Extensions.Options.Options.Create(opciones));

        var obtener = () => proveedor.Obtener();

        obtener.Should().Throw<InvalidOperationException>().Which.Message.Should().NotContain("S3creta!");
    }

    // ---- QR ------------------------------------------------------------------------------------------------

    private static DatosTimbre Timbre(bool resumen) =>
        new("132154789", "130000001", "E310000000007", new DateOnly(2026, 11, 10), 236m, new DateTime(2026, 11, 10, 14, 32, 5), "Ab+/12", resumen);

    [Fact]
    public void Qr_ComprobanteGeneral_ApuntaAConsultaTimbreConTodosLosDatos()
    {
        var url = GeneradorQr.UrlConsulta(Timbre(resumen: false));

        url.Should().StartWith("https://ecf.dgii.gov.do/ecf/ConsultaTimbre?RncEmisor=132154789&RncComprador=130000001&ENCF=E310000000007");
        url.Should().Contain("FechaEmision=10-11-2026").And.Contain("MontoTotal=236.00");
        url.Should().Contain("FechaFirma=10-11-2026%2014%3A32%3A05");
        url.Should().EndWith("CodigoSeguridad=Ab%2B%2F12", "los caracteres especiales del código van codificados");
    }

    [Fact]
    public void Qr_ConsumoPorResumen_ApuntaAConsultaTimbreFCConMenosDatos()
    {
        var url = GeneradorQr.UrlConsulta(Timbre(resumen: true));

        url.Should().StartWith("https://fc.dgii.gov.do/eCF/ConsultaTimbreFC?RncEmisor=132154789&ENCF=E310000000007&MontoTotal=236.00");
        url.Should().NotContain("RncComprador").And.NotContain("FechaFirma");
    }

    [Fact]
    public void Qr_GeneraUnaImagenPng()
    {
        var png = GeneradorQr.Png(GeneradorQr.UrlConsulta(Timbre(resumen: false)));

        png.Take(4).Should().Equal(0x89, 0x50, 0x4E, 0x47);
    }

    [Theory]
    [InlineData(TipoEcf.Consumo, 249_999.99, true)]
    [InlineData(TipoEcf.Consumo, 250_000, false)]
    [InlineData(TipoEcf.CreditoFiscal, 100, false)]
    [InlineData(TipoEcf.NotaCredito, 100, false)]
    public void Resumen_SoloAplicaAConsumoBajoElUmbral(TipoEcf tipo, double monto, bool esperado)
    {
        GeneradorQr.UsaResumen(tipo, (decimal)monto, 250_000m).Should().Be(esperado);
    }

    // ---- Emisor simulado -----------------------------------------------------------------------------------

    private static SolicitudEnvio Solicitud(DatosEcf datos, Func<string, string>? alterar = null)
    {
        var xml = ServiciosPrueba.Firmador().Firmar(GeneradorXmlEcf.Generar(datos), DateTime.Now).Xml;
        return new SolicitudEnvio(datos.Tipo, datos.ENcf, alterar?.Invoke(xml) ?? xml, EsResumen: false);
    }

    [Fact]
    public async Task Simulador_ComprobanteCorrecto_LoAceptaConTrackId()
    {
        var r = await ServiciosPrueba.Emisor().EnviarAsync(Solicitud(Datos()));

        r.Estado.Should().Be(EstadoDgii.Aceptado);
        r.TrackId.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Simulador_Resumen_LoAceptaSinTrackId()
    {
        var datos = Datos(TipoEcf.Consumo);
        var resumen = ServiciosPrueba.Firmador().Firmar(GeneradorXmlEcf.GenerarResumen(datos, "AbC123"), DateTime.Now).Xml;

        var r = await ServiciosPrueba.Emisor().EnviarAsync(new SolicitudEnvio(datos.Tipo, datos.ENcf, resumen, EsResumen: true));

        r.Estado.Should().Be(EstadoDgii.Aceptado);
        r.TrackId.Should().BeNull();
    }

    [Fact]
    public async Task Simulador_DocumentoAlterado_LoRechazaPorFirma()
    {
        var r = await ServiciosPrueba.Emisor().EnviarAsync(Solicitud(Datos(), xml => xml.Replace("Cliente Uno SRL", "Otro Cliente")));

        r.Estado.Should().Be(EstadoDgii.Rechazado);
        r.Mensaje.Should().Contain("firma");
    }

    [Fact]
    public async Task Simulador_TotalesQueNoCuadran_LosRechaza()
    {
        var r = await ServiciosPrueba.Emisor().EnviarAsync(Solicitud(Datos() with { MontoTotal = 999m }));

        r.Estado.Should().Be(EstadoDgii.Rechazado);
        r.Mensaje.Should().Contain("totales");
    }

    [Fact]
    public async Task Simulador_RncDeOtroEmisor_LoRechaza()
    {
        var datos = Datos();
        var r = await ServiciosPrueba.Emisor().EnviarAsync(Solicitud(datos with { Emisor = datos.Emisor with { Rnc = "130000001" } }));

        r.Estado.Should().Be(EstadoDgii.Rechazado);
        r.Mensaje.Should().Contain("RNC");
    }

    [Fact]
    public async Task Simulador_ENcfDeOtroTipo_LoRechaza()
    {
        var r = await ServiciosPrueba.Emisor().EnviarAsync(Solicitud(Datos() with { ENcf = "E320000000007" }));

        r.Estado.Should().Be(EstadoDgii.Rechazado);
        r.Mensaje.Should().Contain("e-NCF");
    }

    [Fact]
    public async Task Simulador_RechazoForzado_RechazaAunqueElComprobanteSeaCorrecto()
    {
        var opciones = ServiciosPrueba.OpcionesEcf();
        opciones.Simulador.ForzarRechazo = true;

        var r = await new EmisorEcfSimulado(Microsoft.Extensions.Options.Options.Create(opciones)).EnviarAsync(Solicitud(Datos()));

        r.Estado.Should().Be(EstadoDgii.Rechazado);
    }
}
