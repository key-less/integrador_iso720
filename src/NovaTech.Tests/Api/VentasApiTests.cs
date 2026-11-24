using System.Net;
using NovaTech.Tests.Integracion;

namespace NovaTech.Tests.Api;

/// <summary>
/// <c>POST /api/ventas</c> de punta a punta: emisión real, idempotencia por <c>claveOperacion</c>, validación,
/// reglas de negocio y conflicto de clave ajena. Usa las mismas reglas que la pantalla MVC porque el controlador
/// llama a <c>IEmisionService.EmitirDirectoAsync</c>.
/// </summary>
public class VentasApiTests : IClassFixture<NovaTechWebFactory>
{
    private readonly NovaTechWebFactory _factory;

    public VentasApiTests(NovaTechWebFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task TC59_VentaValida_201LocationYFactura()
    {
        var datos = await _factory.SembrarAsync("v59a", stock: 20, precio: 1_000m);
        var cliente = await _factory.ClienteApiAsync(NovaTechWebFactory.SupervisorEmail);
        var clave = Guid.NewGuid();

        var respuesta = await cliente.PostVentaAsync(ApiPrueba.Venta(clave, datos.ClienteId, "Efectivo", (datos.ProductoId, 2, 0m)));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Created, await respuesta.Content.ReadAsStringAsync());
        respuesta.Headers.Location.Should().NotBeNull();
        var json = await respuesta.JsonAsync();
        var facturaId = json["facturaId"]!.GetValue<int>();
        respuesta.Headers.Location!.ToString().Should().EndWith($"/api/facturas/{facturaId}");

        json["ventaId"]!.GetValue<int>().Should().BePositive();
        json["numeroVenta"]!.GetValue<string>().Should().StartWith("V-");
        json["numeroFactura"]!.GetValue<string>().Should().StartWith("F-");
        json["encf"]!.GetValue<string>().Should().HaveLength(13);
        json["total"]!.GetValue<decimal>().Should().Be(2_360m);
        json["estadoDgii"]!.GetValue<string>().Should().Be("Aceptado");
        json["esReintento"]!.GetValue<bool>().Should().BeFalse();
        json["mensaje"]!.GetValue<string>().Should().Contain("registrada");

        (await _factory.ContarVentasAsync(clave)).Should().Be(1);
        (await cliente.GetAsync(respuesta.Headers.Location!.ToString())).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task TC59_ReintentoConLaMismaClave_200SinDuplicar()
    {
        var datos = await _factory.SembrarAsync("v59b", stock: 20);
        var cliente = await _factory.ClienteApiAsync(NovaTechWebFactory.SupervisorEmail);
        var clave = Guid.NewGuid();
        var solicitud = ApiPrueba.Venta(clave, datos.ClienteId, "Efectivo", (datos.ProductoId, 1, 0m));

        var primera = await cliente.PostVentaAsync(solicitud);
        var segunda = await cliente.PostVentaAsync(solicitud);

        primera.StatusCode.Should().Be(HttpStatusCode.Created);
        segunda.StatusCode.Should().Be(HttpStatusCode.OK, await segunda.Content.ReadAsStringAsync());
        var json = await segunda.JsonAsync();
        json["esReintento"]!.GetValue<bool>().Should().BeTrue();
        json["facturaId"]!.GetValue<int>().Should().Be((await primera.JsonAsync())["facturaId"]!.GetValue<int>());
        (await _factory.ContarVentasAsync(clave)).Should().Be(1, "la clave de operación es la barrera de idempotencia");
    }

    [Fact]
    public async Task TC59_ClaveDeOtraOperacion_409SinRevelarLaVentaAjena()
    {
        var datos = await _factory.SembrarAsync("v59c", stock: 20);
        var admin = await _factory.ClienteApiAsync(NovaTechWebFactory.AdminEmail);
        var vendedor = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);
        var clave = Guid.NewGuid();
        var solicitud = ApiPrueba.Venta(clave, datos.ClienteId, "Efectivo", (datos.ProductoId, 1, 0m));

        (await admin.PostVentaAsync(solicitud)).StatusCode.Should().Be(HttpStatusCode.Created);

        var problema = await (await vendedor.PostVentaAsync(solicitud))
            .DebeSerProblemaAsync(HttpStatusCode.Conflict, "Concurrencia");

        problema["detail"]!.GetValue<string>().Should().Be(NovaTech.Web.Api.Controllers.VentasApiController.MensajeClaveAjena);
        (await _factory.ContarVentasAsync(clave)).Should().Be(1);
    }

    [Fact]
    public async Task TC59_SinStock_422StockInsuficiente()
    {
        var datos = await _factory.SembrarAsync("v59d", stock: 1);
        var cliente = await _factory.ClienteApiAsync(NovaTechWebFactory.SupervisorEmail);

        var problema = await (await cliente.PostVentaAsync(
                ApiPrueba.Venta(Guid.NewGuid(), datos.ClienteId, "Efectivo", (datos.ProductoId, 2, 0m))))
            .DebeSerProblemaAsync(HttpStatusCode.UnprocessableEntity, "StockInsuficiente");

        problema["detail"]!.GetValue<string>().Should().Contain("Existencia insuficiente");
    }

    [Fact]
    public async Task TC59_CreditoExcedido_422CreditoNoPermitido()
    {
        var datos = await _factory.SembrarAsync("v59e", stock: 20, limiteCredito: 1_000m, precio: 1_000m);
        var cliente = await _factory.ClienteApiAsync(NovaTechWebFactory.SupervisorEmail);

        // 2 x 1,000 + ITBIS = 2,360, por encima del límite de 1,000.
        var problema = await (await cliente.PostVentaAsync(
                ApiPrueba.Venta(Guid.NewGuid(), datos.ClienteId, "Credito", (datos.ProductoId, 2, 0m))))
            .DebeSerProblemaAsync(HttpStatusCode.UnprocessableEntity, "CreditoNoPermitido");

        problema["detail"]!.GetValue<string>().Should().Contain("crédito disponible");
    }

    [Fact]
    public async Task TC59_DescuentoMayorAlDelRol_422DescuentoNoPermitido()
    {
        var datos = await _factory.SembrarAsync("v59f", stock: 20);
        var vendedor = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);

        // El vendedor puede descontar hasta 10 %; 50 % debe rechazarse antes de tocar inventario.
        var problema = await (await vendedor.PostVentaAsync(
                ApiPrueba.Venta(Guid.NewGuid(), datos.ClienteId, "Efectivo", (datos.ProductoId, 1, 50m))))
            .DebeSerProblemaAsync(HttpStatusCode.UnprocessableEntity, "DescuentoNoPermitido");

        problema["detail"]!.GetValue<string>().Should().Contain("10 %");
    }

    [Fact]
    public async Task TC59_SolicitudIncompleta_400ConCamposEnEspanol()
    {
        var datos = await _factory.SembrarAsync("v59g");
        var cliente = await _factory.ClienteApiAsync(NovaTechWebFactory.SupervisorEmail);

        var problema = await (await cliente.PostVentaAsync(new
            {
                clienteId = datos.ClienteId
            }))
            .DebeSerProblemaAsync(HttpStatusCode.BadRequest);

        var errores = problema["errors"]!.AsObject();
        errores.Should().ContainKey("ClaveOperacion");
        errores.Should().ContainKey("MetodoPago");
        errores.Should().ContainKey("Lineas");
        problema["title"]!.GetValue<string>().Should().Be("La solicitud tiene errores de validación");
    }

    [Fact]
    public async Task TC59_ClienteInexistente_422ClienteNoDisponible()
    {
        var datos = await _factory.SembrarAsync("v59h");
        var cliente = await _factory.ClienteApiAsync(NovaTechWebFactory.SupervisorEmail);

        await (await cliente.PostVentaAsync(
                ApiPrueba.Venta(Guid.NewGuid(), 999_999, "Efectivo", (datos.ProductoId, 1, 0m))))
            .DebeSerProblemaAsync(HttpStatusCode.UnprocessableEntity, "ClienteNoDisponible");
    }

    [Fact]
    public async Task TC59_ProductoInexistente_422ProductoNoDisponible()
    {
        var datos = await _factory.SembrarAsync("v59i");
        var cliente = await _factory.ClienteApiAsync(NovaTechWebFactory.SupervisorEmail);

        await (await cliente.PostVentaAsync(
                ApiPrueba.Venta(Guid.NewGuid(), datos.ClienteId, "Efectivo", (999_999, 1, 0m))))
            .DebeSerProblemaAsync(HttpStatusCode.UnprocessableEntity, "ProductoNoDisponible");
    }
}
