using System.Net;
using NovaTech.Tests.Integracion;

namespace NovaTech.Tests.Api;

/// <summary>
/// <c>GET /api/facturas/{id}</c> y <c>GET /api/facturas/{id}/pdf</c>: forma del JSON, alcance del vendedor
/// (una factura ajena responde 404, no 403) y representación impresa real generada por QuestPDF.
/// </summary>
public class FacturasApiTests : IClassFixture<NovaTechWebFactory>
{
    private readonly NovaTechWebFactory _factory;

    public FacturasApiTests(NovaTechWebFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task TC60_FacturaPropia_200ConClienteLineasTotalesYComprobante()
    {
        var datos = await _factory.SembrarAsync("f60a", stock: 20, precio: 1_000m);
        var vendedor = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);
        var facturaId = await vendedor.VenderAsync(_factory, datos, cantidad: 2);

        var respuesta = await vendedor.GetAsync($"/api/facturas/{facturaId}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
        var json = await respuesta.JsonAsync();
        json["id"]!.GetValue<int>().Should().Be(facturaId);
        json["numeroFactura"]!.GetValue<string>().Should().StartWith("F-");
        json["encf"]!.GetValue<string>().Should().HaveLength(13);
        json["tipoComprobante"]!.GetValue<string>().Should().Be("CreditoFiscal");
        json["estado"]!.GetValue<string>().Should().Be("Pagada");
        json["metodoPago"]!.GetValue<string>().Should().Be("Efectivo");
        json["cliente"]!["id"]!.GetValue<int>().Should().Be(datos.ClienteId);
        json["cliente"]!["documento"]!.GetValue<string>().Should().NotBeNullOrWhiteSpace();
        json["vendedor"]!.GetValue<string>().Should().Be(NovaTechWebFactory.NombreVendedor);
        json["subTotal"]!.GetValue<decimal>().Should().Be(2_000m);
        json["descuentoTotal"]!.GetValue<decimal>().Should().Be(0m);
        json["itbis"]!.GetValue<decimal>().Should().Be(360m);
        json["total"]!.GetValue<decimal>().Should().Be(2_360m);
        json["saldoPendiente"]!.GetValue<decimal>().Should().Be(0m);

        var linea = json["lineas"]![0]!;
        linea["cantidad"]!.GetValue<int>().Should().Be(2);
        linea["precioUnitario"]!.GetValue<decimal>().Should().Be(1_000m);
        linea["itbis"]!.GetValue<decimal>().Should().Be(360m);
        linea["total"]!.GetValue<decimal>().Should().Be(2_000m);

        var comprobante = json["comprobante"]!;
        comprobante["encf"]!.GetValue<string>().Should().Be(json["encf"]!.GetValue<string>());
        comprobante["estadoDgii"]!.GetValue<string>().Should().Be("Aceptado");
        comprobante["urlConsulta"]!.GetValue<string>().Should().NotBeNullOrWhiteSpace();
        json["pagos"]!.AsArray().Should().BeEmpty();
        json["notasCredito"]!.AsArray().Should().BeEmpty();
    }

    [Fact]
    public async Task TC60_FacturaACredito_SaldoVencimientoYEstadoEmitida()
    {
        var datos = await _factory.SembrarAsync("f60b", stock: 20, precio: 1_000m);
        var vendedor = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);
        var facturaId = await vendedor.VenderAsync(_factory, datos, cantidad: 2, metodoPago: "Credito");

        var json = await (await vendedor.GetAsync($"/api/facturas/{facturaId}")).JsonAsync();

        json["metodoPago"]!.GetValue<string>().Should().Be("Credito");
        json["estado"]!.GetValue<string>().Should().Be("Emitida");
        json["saldoPendiente"]!.GetValue<decimal>().Should().Be(2_360m);
        json["fechaVencimiento"]!.GetValue<DateTime>().Should().BeAfter(json["fechaEmision"]!.GetValue<DateTime>());
    }

    [Fact]
    public async Task TC60_FacturaAjena_404SinRevelarQueExiste()
    {
        var datos = await _factory.SembrarAsync("f60c", stock: 20);
        var admin = await _factory.ClienteApiAsync(NovaTechWebFactory.AdminEmail);
        var vendedor = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);
        var facturaId = await admin.VenderAsync(_factory, datos);

        var problema = await (await vendedor.GetAsync($"/api/facturas/{facturaId}"))
            .DebeSerProblemaAsync(HttpStatusCode.NotFound);

        problema["detail"]!.GetValue<string>().Should().Contain("No existe la factura");
    }

    [Fact]
    public async Task TC60_FacturaInexistente_404()
    {
        var vendedor = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);

        await (await vendedor.GetAsync("/api/facturas/999999")).DebeSerProblemaAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task TC60_PdfPropio_200ConArchivoPdf()
    {
        var datos = await _factory.SembrarAsync("f60d", stock: 20);
        var vendedor = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);
        var facturaId = await vendedor.VenderAsync(_factory, datos);

        var respuesta = await vendedor.GetAsync($"/api/facturas/{facturaId}/pdf");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        respuesta.Content.Headers.ContentDisposition!.FileName.Should().Contain(".pdf");
        var bytes = await respuesta.Content.ReadAsByteArrayAsync();
        bytes.Should().NotBeEmpty();
        bytes.Length.Should().BeGreaterThan(1_000);
        System.Text.Encoding.ASCII.GetString(bytes, 0, 4).Should().Be("%PDF");
    }

    [Fact]
    public async Task TC60_PdfAjeno_404()
    {
        var datos = await _factory.SembrarAsync("f60e", stock: 20);
        var admin = await _factory.ClienteApiAsync(NovaTechWebFactory.AdminEmail);
        var vendedor = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);
        var facturaId = await admin.VenderAsync(_factory, datos);

        await (await vendedor.GetAsync($"/api/facturas/{facturaId}/pdf"))
            .DebeSerProblemaAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task TC60_PdfInexistente_404()
    {
        var vendedor = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);

        await (await vendedor.GetAsync("/api/facturas/999999/pdf")).DebeSerProblemaAsync(HttpStatusCode.NotFound);
    }
}
