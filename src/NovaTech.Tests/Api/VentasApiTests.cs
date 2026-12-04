using System.Net;
using System.Net.Http.Json;
using NovaTech.Tests.Integracion;

namespace NovaTech.Tests.Api;

/// <summary>
/// Ventas por la API con control de cuatro ojos: <c>POST /api/ventas</c> deja la venta pendiente sin tocar el inventario;
/// otra persona con <c>Ventas.Autorizar</c> la autoriza (descuenta el inventario y emite la factura) o la rechaza con un motivo.
/// </summary>
public class VentasApiTests : IClassFixture<NovaTechWebFactory>
{
    private readonly NovaTechWebFactory _factory;

    public VentasApiTests(NovaTechWebFactory factory)
    {
        _factory = factory;
    }

    private Task<int> ExistenciaAsync(int productoId) =>
        _factory.EnContextoAsync(ctx => Task.FromResult(ctx.Inventarios.Single(i => i.ProductoId == productoId).CantidadStock));

    [Fact]
    public async Task TC59_Solicitud_202PendienteSinTocarInventario()
    {
        var datos = await _factory.SembrarAsync("v59a", stock: 20, precio: 1_000m);
        var vendedor = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);
        var clave = Guid.NewGuid();

        var respuesta = await vendedor.PostVentaAsync(ApiPrueba.Venta(clave, datos.ClienteId, "Efectivo", (datos.ProductoId, 2, 0m)));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Accepted, await respuesta.Content.ReadAsStringAsync());
        var json = await respuesta.JsonAsync();
        var ventaId = json["ventaId"]!.GetValue<int>();
        respuesta.Headers.Location!.ToString().Should().EndWith($"/api/ventas/{ventaId}");
        json["numeroVenta"]!.GetValue<string>().Should().StartWith("P-");
        json["estado"]!.GetValue<string>().Should().Be("Pendiente");
        json["total"]!.GetValue<decimal>().Should().Be(2_360m);
        json["esReintento"]!.GetValue<bool>().Should().BeFalse();
        json["mensaje"]!.GetValue<string>().Should().Contain("autorice");

        (await ExistenciaAsync(datos.ProductoId)).Should().Be(20, "el inventario solo se descuenta al autorizar");
        (await _factory.ContarFacturasDeClienteAsync(datos.ClienteId)).Should().Be(0);
        (await vendedor.GetAsync(respuesta.Headers.Location)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task TC59_ReintentoConLaMismaClave_200SinDuplicar()
    {
        var datos = await _factory.SembrarAsync("v59b", stock: 20);
        var vendedor = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);
        var clave = Guid.NewGuid();
        var solicitud = ApiPrueba.Venta(clave, datos.ClienteId, "Efectivo", (datos.ProductoId, 1, 0m));

        var primera = await vendedor.PostVentaAsync(solicitud);
        var segunda = await vendedor.PostVentaAsync(solicitud);

        primera.StatusCode.Should().Be(HttpStatusCode.Accepted);
        segunda.StatusCode.Should().Be(HttpStatusCode.OK, await segunda.Content.ReadAsStringAsync());
        var json = await segunda.JsonAsync();
        json["esReintento"]!.GetValue<bool>().Should().BeTrue();
        json["ventaId"]!.GetValue<int>().Should().Be((await primera.JsonAsync())["ventaId"]!.GetValue<int>());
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

        (await admin.PostVentaAsync(solicitud)).StatusCode.Should().Be(HttpStatusCode.Accepted);

        var problema = await (await vendedor.PostVentaAsync(solicitud)).DebeSerProblemaAsync(HttpStatusCode.Conflict, "Concurrencia");

        problema["detail"]!.GetValue<string>().Should().Be(NovaTech.Application.Services.VentaService.MensajeClaveAjena);
        (await _factory.ContarVentasAsync(clave)).Should().Be(1);
    }

    [Fact]
    public async Task TC59_SinStock_422StockInsuficienteSinRevelarLaCantidad()
    {
        var datos = await _factory.SembrarAsync("v59d", stock: 7);
        var vendedor = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);

        var problema = await (await vendedor.PostVentaAsync(
                ApiPrueba.Venta(Guid.NewGuid(), datos.ClienteId, "Efectivo", (datos.ProductoId, 8, 0m))))
            .DebeSerProblemaAsync(HttpStatusCode.UnprocessableEntity, "StockInsuficiente");

        problema["detail"]!.GetValue<string>().Should().Contain("No hay existencia suficiente").And.NotContain("7");
    }

    [Fact]
    public async Task TC59_CreditoExcedido_SeDetectaAlAutorizar_422CreditoNoPermitido()
    {
        var datos = await _factory.SembrarAsync("v59e", stock: 20, limiteCredito: 1_000m, precio: 1_000m);
        var vendedor = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);
        var supervisor = await _factory.ClienteApiAsync(NovaTechWebFactory.SupervisorEmail);

        // 2 x 1,000 + ITBIS = 2,360, por encima del límite de 1,000. El crédito se evalúa con los datos del momento de autorizar.
        var ventaId = await vendedor.SolicitarAsync(ApiPrueba.Venta(Guid.NewGuid(), datos.ClienteId, "Credito", (datos.ProductoId, 2, 0m)));

        var problema = await (await supervisor.PostAsync($"/api/ventas/{ventaId}/autorizar", null))
            .DebeSerProblemaAsync(HttpStatusCode.UnprocessableEntity, "CreditoNoPermitido");

        problema["detail"]!.GetValue<string>().Should().Contain("crédito disponible");
        (await ExistenciaAsync(datos.ProductoId)).Should().Be(20);
    }

    [Fact]
    public async Task TC59_DescuentoMayorAlDelRol_422DescuentoNoPermitido()
    {
        var datos = await _factory.SembrarAsync("v59f", stock: 20);
        var vendedor = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);

        // El vendedor puede descontar hasta 10 %; 50 % se rechaza antes de crear la venta.
        var problema = await (await vendedor.PostVentaAsync(
                ApiPrueba.Venta(Guid.NewGuid(), datos.ClienteId, "Efectivo", (datos.ProductoId, 1, 50m))))
            .DebeSerProblemaAsync(HttpStatusCode.UnprocessableEntity, "DescuentoNoPermitido");

        problema["detail"]!.GetValue<string>().Should().Contain("10 %");
    }

    [Fact]
    public async Task TC59_SolicitudIncompleta_400ConCamposEnEspanol()
    {
        var datos = await _factory.SembrarAsync("v59g");
        var vendedor = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);

        var problema = await (await vendedor.PostVentaAsync(new { clienteId = datos.ClienteId }))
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
        var vendedor = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);

        await (await vendedor.PostVentaAsync(ApiPrueba.Venta(Guid.NewGuid(), 999_999, "Efectivo", (datos.ProductoId, 1, 0m))))
            .DebeSerProblemaAsync(HttpStatusCode.UnprocessableEntity, "ClienteNoDisponible");
    }

    [Fact]
    public async Task TC59_ProductoInexistente_422ProductoNoDisponible()
    {
        var datos = await _factory.SembrarAsync("v59i");
        var vendedor = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);

        await (await vendedor.PostVentaAsync(ApiPrueba.Venta(Guid.NewGuid(), datos.ClienteId, "Efectivo", (999_999, 1, 0m))))
            .DebeSerProblemaAsync(HttpStatusCode.UnprocessableEntity, "ProductoNoDisponible");
    }

    [Fact]
    public async Task TC247_FlujoCompleto_ElSupervisorVeLaPendienteYAlAutorizarSeDescuentaElInventario()
    {
        var datos = await _factory.SembrarAsync("v247a", stock: 20, precio: 1_000m);
        var vendedor = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);
        var supervisor = await _factory.ClienteApiAsync(NovaTechWebFactory.SupervisorEmail);
        var ventaId = await vendedor.SolicitarAsync(ApiPrueba.Venta(Guid.NewGuid(), datos.ClienteId, "Efectivo", (datos.ProductoId, 3, 0m)));

        var pendientes = await (await supervisor.GetAsync("/api/ventas?estado=Pendiente&tamanoPagina=50")).JsonAsync();
        var item = pendientes["items"]!.AsArray().Single(i => i!["id"]!.GetValue<int>() == ventaId)!;
        item["vendedor"]!.GetValue<string>().Should().Be(NovaTechWebFactory.NombreVendedor);
        item["estado"]!.GetValue<string>().Should().Be("Pendiente");

        var detalle = await (await supervisor.GetAsync($"/api/ventas/{ventaId}")).JsonAsync();
        detalle["puedeAutorizar"]!.GetValue<bool>().Should().BeTrue();
        detalle["lineas"]!.AsArray().Should().ContainSingle();

        var autorizada = await supervisor.PostAsync($"/api/ventas/{ventaId}/autorizar", null);

        autorizada.StatusCode.Should().Be(HttpStatusCode.OK, await autorizada.Content.ReadAsStringAsync());
        var json = await autorizada.JsonAsync();
        json["numeroVenta"]!.GetValue<string>().Should().StartWith("V-");
        json["numeroFactura"]!.GetValue<string>().Should().StartWith("F-");
        json["encf"]!.GetValue<string>().Should().HaveLength(13);
        json["total"]!.GetValue<decimal>().Should().Be(3_540m);
        (await ExistenciaAsync(datos.ProductoId)).Should().Be(17);

        var vista = await (await vendedor.GetAsync($"/api/ventas/{ventaId}")).JsonAsync();
        vista["estado"]!.GetValue<string>().Should().Be("Facturada");
        vista["facturaId"]!.GetValue<int>().Should().Be(json["facturaId"]!.GetValue<int>());
        vista["revisadaPor"]!.GetValue<string>().Should().Be("Supervisor Prueba");
        vista["puedeAutorizar"]!.GetValue<bool>().Should().BeFalse();
        (await vendedor.GetAsync($"/api/facturas/{json["facturaId"]}")).StatusCode.Should().Be(HttpStatusCode.OK,
            "el vendedor consulta la factura de su venta aunque la haya emitido otra persona");
    }

    [Fact]
    public async Task TC248_SupervisorNoAutorizaSuPropiaVenta_403AutorizacionNoPermitida()
    {
        var datos = await _factory.SembrarAsync("v248a", stock: 20);
        var supervisor = await _factory.ClienteApiAsync(NovaTechWebFactory.SupervisorEmail);
        var ventaId = await supervisor.SolicitarAsync(ApiPrueba.Venta(Guid.NewGuid(), datos.ClienteId, "Efectivo", (datos.ProductoId, 1, 0m)));

        (await (await supervisor.GetAsync($"/api/ventas/{ventaId}")).JsonAsync())["puedeAutorizar"]!.GetValue<bool>().Should().BeFalse();
        var problema = await (await supervisor.PostAsync($"/api/ventas/{ventaId}/autorizar", null))
            .DebeSerProblemaAsync(HttpStatusCode.Forbidden, "AutorizacionNoPermitida");

        problema["detail"]!.GetValue<string>().Should().Contain("otra persona");
        (await ExistenciaAsync(datos.ProductoId)).Should().Be(20);

        var admin = await _factory.ClienteApiAsync(NovaTechWebFactory.AdminEmail);
        (await admin.PostAsync($"/api/ventas/{ventaId}/autorizar", null)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task TC248_VendedorNoAutorizaNiRechaza_403()
    {
        var datos = await _factory.SembrarAsync("v248b", stock: 20);
        var supervisor = await _factory.ClienteApiAsync(NovaTechWebFactory.SupervisorEmail);
        var vendedor = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);
        var ventaId = await supervisor.SolicitarAsync(ApiPrueba.Venta(Guid.NewGuid(), datos.ClienteId, "Efectivo", (datos.ProductoId, 1, 0m)));

        (await vendedor.PostAsync($"/api/ventas/{ventaId}/autorizar", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await vendedor.PostAsJsonAsync($"/api/ventas/{ventaId}/rechazar", new { motivo = "No me corresponde" })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ExistenciaAsync(datos.ProductoId)).Should().Be(20);
    }

    [Fact]
    public async Task TC249_Rechazar_ConMotivo_ElVendedorLoVeYYaNoSeAutoriza()
    {
        var datos = await _factory.SembrarAsync("v249a", stock: 20);
        var vendedor = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);
        var supervisor = await _factory.ClienteApiAsync(NovaTechWebFactory.SupervisorEmail);
        var ventaId = await vendedor.SolicitarAsync(ApiPrueba.Venta(Guid.NewGuid(), datos.ClienteId, "Efectivo", (datos.ProductoId, 2, 0m)));

        var rechazo = await supervisor.PostAsJsonAsync($"/api/ventas/{ventaId}/rechazar", new { motivo = "El cliente no presentó identificación." });

        rechazo.StatusCode.Should().Be(HttpStatusCode.OK, await rechazo.Content.ReadAsStringAsync());
        (await rechazo.JsonAsync())["estado"]!.GetValue<string>().Should().Be("Rechazada");

        var vista = await (await vendedor.GetAsync($"/api/ventas/{ventaId}")).JsonAsync();
        vista["estado"]!.GetValue<string>().Should().Be("Rechazada");
        vista["motivoRechazo"]!.GetValue<string>().Should().Be("El cliente no presentó identificación.");
        vista["facturaId"].Should().BeNull();

        await (await supervisor.PostAsync($"/api/ventas/{ventaId}/autorizar", null)).DebeSerProblemaAsync(HttpStatusCode.Conflict, "Concurrencia");
        (await ExistenciaAsync(datos.ProductoId)).Should().Be(20);
    }

    [Fact]
    public async Task TC249_Rechazar_SinMotivo_400()
    {
        var datos = await _factory.SembrarAsync("v249b", stock: 20);
        var vendedor = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);
        var supervisor = await _factory.ClienteApiAsync(NovaTechWebFactory.SupervisorEmail);
        var ventaId = await vendedor.SolicitarAsync(ApiPrueba.Venta(Guid.NewGuid(), datos.ClienteId, "Efectivo", (datos.ProductoId, 1, 0m)));

        var problema = await (await supervisor.PostAsJsonAsync($"/api/ventas/{ventaId}/rechazar", new { motivo = " " }))
            .DebeSerProblemaAsync(HttpStatusCode.BadRequest);

        problema["errors"]!.AsObject().Should().ContainKey("Motivo");
    }

    [Fact]
    public async Task TC250_VendedorSoloVeSusVentas_LaDeOtroEs404()
    {
        var datos = await _factory.SembrarAsync("v250a", stock: 20);
        var vendedor = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);
        var supervisor = await _factory.ClienteApiAsync(NovaTechWebFactory.SupervisorEmail);
        var ajena = await supervisor.SolicitarAsync(ApiPrueba.Venta(Guid.NewGuid(), datos.ClienteId, "Efectivo", (datos.ProductoId, 1, 0m)));
        var propia = await vendedor.SolicitarAsync(ApiPrueba.Venta(Guid.NewGuid(), datos.ClienteId, "Efectivo", (datos.ProductoId, 1, 0m)));

        (await vendedor.GetAsync($"/api/ventas/{ajena}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var lista = await (await vendedor.GetAsync("/api/ventas?tamanoPagina=50")).JsonAsync();
        var ids = lista["items"]!.AsArray().Select(i => i!["id"]!.GetValue<int>()).ToList();
        ids.Should().Contain(propia).And.NotContain(ajena);
    }

    [Fact]
    public async Task TC250_Listar_EstadoInvalido_400()
    {
        var vendedor = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);

        (await vendedor.GetAsync("/api/ventas?estado=Cualquiera")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
