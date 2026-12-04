using System.Net;
using NovaTech.Tests.Integracion;

namespace NovaTech.Tests.Api;

/// <summary><c>GET /api/productos</c> y <c>GET /api/clientes</c>: filtros, paginación, formato JSON y datos que no se exponen.</summary>
public class CatalogoApiTests : IClassFixture<NovaTechWebFactory>
{
    private readonly NovaTechWebFactory _factory;

    public CatalogoApiTests(NovaTechWebFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task TC58_Productos_BusquedaYSoloConStock_PaginadoEnCamelCaseSinCosto()
    {
        var datos = await _factory.SembrarAsync("cat1", stock: 7);
        var cliente = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);

        var respuesta = await cliente.GetAsync("/api/productos?q=API%20cat1&soloConStock=true&pagina=1&tamanoPagina=5");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
        var cuerpo = await respuesta.Content.ReadAsStringAsync();
        cuerpo.Should().NotContainEquivalentOf("costo", "el costo es un dato interno");
        var json = await respuesta.JsonAsync();
        json["pagina"]!.GetValue<int>().Should().Be(1);
        json["tamanoPagina"]!.GetValue<int>().Should().Be(5);
        json["totalRegistros"]!.GetValue<int>().Should().Be(1, "el producto agotado queda fuera con soloConStock");
        json["totalPaginas"]!.GetValue<int>().Should().Be(1);

        var producto = json["items"]![0]!;
        producto["id"]!.GetValue<int>().Should().Be(datos.ProductoId);
        producto["sku"]!.GetValue<string>().Should().Be("API-cat1");
        producto["categoria"]!.GetValue<string>().Should().Be("Cat API cat1");
        producto["precio"]!.GetValue<decimal>().Should().Be(datos.Precio);
        producto["disponible"]!.GetValue<bool>().Should().BeTrue();
        producto.AsObject().Should().NotContainKey("stock", "el punto de venta no conoce la cantidad en existencia")
            .And.NotContainKey("stockMinimo");
        producto["activo"]!.GetValue<bool>().Should().BeTrue();
    }

    [Fact]
    public async Task TC251_Productos_QuienVeInventarioRecibeLaCantidad_ElVendedorSoloSiHayExistencia()
    {
        var datos = await _factory.SembrarAsync("cat251", stock: 7);
        var supervisor = await _factory.ClienteApiAsync(NovaTechWebFactory.SupervisorEmail);
        var vendedor = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);

        var conCantidad = await (await supervisor.GetAsync($"/api/productos/{datos.ProductoId}")).JsonAsync();
        var sinCantidad = await (await vendedor.GetAsync($"/api/productos/{datos.ProductoId}")).JsonAsync();
        var agotado = await (await vendedor.GetAsync($"/api/productos/{datos.ProductoSinStockId}")).JsonAsync();

        conCantidad["stock"]!.GetValue<int>().Should().Be(7);
        conCantidad["stockMinimo"]!.GetValue<int>().Should().Be(2);
        conCantidad["disponible"]!.GetValue<bool>().Should().BeTrue();
        sinCantidad.AsObject().Should().NotContainKey("stock").And.NotContainKey("stockMinimo");
        sinCantidad["disponible"]!.GetValue<bool>().Should().BeTrue();
        agotado["disponible"]!.GetValue<bool>().Should().BeFalse();
    }

    [Fact]
    public async Task TC58_Productos_SinFiltroDeStock_IncluyeAgotadosYFiltraPorCategoria()
    {
        var datos = await _factory.SembrarAsync("cat2");
        var categoriaId = await _factory.EnContextoAsync(ctx => Task.FromResult(ctx.Productos.Single(p => p.Id == datos.ProductoId).CategoriaId));
        var cliente = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);

        var json = await (await cliente.GetAsync($"/api/productos?categoriaId={categoriaId}")).JsonAsync();

        json["items"]!.AsArray().Select(p => p!["sku"]!.GetValue<string>()).Should().BeEquivalentTo(["API-cat2", "AGO-cat2"]);
    }

    [Fact]
    public async Task TC239_Productos_FiltroDeEstado_MuestraInactivosSoloSiSePiden()
    {
        var categoriaId = await SembrarConInactivoAsync("cat6");
        var cliente = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);

        async Task<IEnumerable<string>> SkusAsync(string filtro) =>
            (await (await cliente.GetAsync($"/api/productos?categoriaId={categoriaId}{filtro}")).JsonAsync())["items"]!
                .AsArray().Select(p => p!["sku"]!.GetValue<string>());

        (await SkusAsync("")).Should().BeEquivalentTo(["API-cat6", "AGO-cat6"], "sin filtro se listan solo los activos, con y sin existencia");
        (await SkusAsync("&estado=Activos")).Should().BeEquivalentTo(["API-cat6", "AGO-cat6"]);
        (await SkusAsync("&estado=Inactivos")).Should().BeEquivalentTo(["INA-cat6"]);
        (await SkusAsync("&estado=todos")).Should().BeEquivalentTo(["API-cat6", "AGO-cat6", "INA-cat6"]);
        (await SkusAsync("&estado=Todos&existencia=Agotados")).Should().BeEquivalentTo(["AGO-cat6", "INA-cat6"]);
        (await SkusAsync("&estado=Todos&existencia=ConStock")).Should().BeEquivalentTo(["API-cat6"]);
        (await SkusAsync("&estado=Todos&soloConStock=true")).Should().BeEquivalentTo(["API-cat6"]);
    }

    [Fact]
    public async Task TC239_Productos_InactivoTraeActivoFalse()
    {
        var categoriaId = await SembrarConInactivoAsync("cat7");
        var cliente = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);

        var json = await (await cliente.GetAsync($"/api/productos?categoriaId={categoriaId}&estado=Inactivos")).JsonAsync();

        var producto = json["items"]![0]!;
        producto["activo"]!.GetValue<bool>().Should().BeFalse();
        producto["disponible"]!.GetValue<bool>().Should().BeFalse();
        producto.AsObject().ContainsKey("stock").Should().BeFalse("el vendedor no ve cantidades");
    }

    [Fact]
    public async Task TC240_Productos_ExistenciaBajoMinimo_SoloConStockIgualOMenorAlMinimo()
    {
        var datos = await _factory.SembrarAsync("cat8", stock: 2);
        var categoriaId = await _factory.EnContextoAsync(ctx => Task.FromResult(ctx.Productos.Single(p => p.Id == datos.ProductoId).CategoriaId));
        var cliente = await _factory.ClienteApiAsync(NovaTechWebFactory.SupervisorEmail);

        var bajo = await (await cliente.GetAsync($"/api/productos?categoriaId={categoriaId}&existencia=BajoMinimo")).JsonAsync();
        var agotados = await (await cliente.GetAsync($"/api/productos?categoriaId={categoriaId}&existencia=agotados")).JsonAsync();

        bajo["items"]!.AsArray().Select(p => p!["sku"]!.GetValue<string>()).Should().BeEquivalentTo(["API-cat8"], "stock 2 con mínimo 2 está en el mínimo; el agotado no cuenta como bajo mínimo");
        agotados["items"]!.AsArray().Select(p => p!["sku"]!.GetValue<string>()).Should().BeEquivalentTo(["AGO-cat8"]);
    }

    [Fact]
    public async Task TC254_Productos_BajoMinimoSinInventarioVer_403SinRevelarNada()
    {
        var cliente = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);

        var problema = await (await cliente.GetAsync("/api/productos?existencia=BajoMinimo")).DebeSerProblemaAsync(HttpStatusCode.Forbidden);

        problema.ToJsonString().Should().NotContain("items");
        (await cliente.GetAsync("/api/productos?existencia=Agotados")).StatusCode.Should().Be(HttpStatusCode.OK, "agotado o disponible sí lo ve el vendedor");
    }

    [Theory]
    [InlineData("/api/productos?estado=quizas", "estado")]
    [InlineData("/api/productos?estado=7", "estado")]
    [InlineData("/api/productos?existencia=poca", "existencia")]
    [InlineData("/api/productos?existencia=Agotados&soloConStock=true", "soloConStock")]
    public async Task TC240_FiltrosDeEstadoYExistenciaInvalidos_400ConElCampo(string ruta, string campo)
    {
        var cliente = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);

        var problema = await (await cliente.GetAsync(ruta)).DebeSerProblemaAsync(HttpStatusCode.BadRequest);

        problema["errors"]!.AsObject().Select(e => e.Key).Should().Contain(k => k.Equals(campo, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Siembra los productos de <see cref="ApiPrueba.SembrarAsync"/> y uno descontinuado en la misma categoría.</summary>
    private async Task<int> SembrarConInactivoAsync(string sufijo)
    {
        var datos = await _factory.SembrarAsync(sufijo, stock: 7);
        return await _factory.EnContextoAsync(async ctx =>
        {
            var categoriaId = ctx.Productos.Single(p => p.Id == datos.ProductoId).CategoriaId;
            var descontinuado = new NovaTech.Domain.Entities.Producto
            {
                CategoriaId = categoriaId,
                CodigoSKU = "INA-" + sufijo,
                Nombre = "Descontinuado API " + sufijo,
                PrecioUnitario = 500m,
                CostoUnitario = 300m
            };
            ctx.Productos.Add(descontinuado);
            await ctx.SaveChangesAsync();
            // El contexto activa toda entidad nueva al guardarla: se desactiva en un segundo guardado.
            descontinuado.IsActive = false;
            await ctx.SaveChangesAsync();
            return categoriaId;
        });
    }

    [Theory]
    [InlineData("/api/productos?tamanoPagina=500", "tamanoPagina")]
    [InlineData("/api/productos?pagina=0", "pagina")]
    [InlineData("/api/clientes?tamanoPagina=0", "tamanoPagina")]
    [InlineData("/api/productos?soloConStock=quizas", "soloConStock")]
    public async Task TC58_ParametrosFueraDeRango_400ConElCampo(string ruta, string campo)
    {
        var cliente = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);

        var problema = await (await cliente.GetAsync(ruta)).DebeSerProblemaAsync(HttpStatusCode.BadRequest);

        problema["errors"]!.AsObject().Select(e => e.Key).Should().Contain(k => k.Equals(campo, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task TC58_ProductoPorId_200Y404()
    {
        var datos = await _factory.SembrarAsync("cat3");
        var cliente = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);

        var encontrado = await (await cliente.GetAsync($"/api/productos/{datos.ProductoId}")).JsonAsync();
        var inexistente = await cliente.GetAsync("/api/productos/999999");

        encontrado["nombre"]!.GetValue<string>().Should().Be("Producto API cat3");
        encontrado["descripcion"]!.GetValue<string>().Should().Be("Descripción cat3");
        var problema = await inexistente.DebeSerProblemaAsync(HttpStatusCode.NotFound);
        problema["detail"]!.GetValue<string>().Should().Contain("999999");
    }

    [Fact]
    public async Task TC58_Clientes_ListadoConCreditoYEnumsComoTexto()
    {
        var datos = await _factory.SembrarAsync("cli1", limiteCredito: 25_000m);
        var cliente = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);

        var json = await (await cliente.GetAsync("/api/clientes?q=Empresa%20API%20cli1")).JsonAsync();

        json["totalRegistros"]!.GetValue<int>().Should().Be(1);
        var empresa = json["items"]![0]!;
        empresa["id"]!.GetValue<int>().Should().Be(datos.ClienteId);
        empresa["tipoDocumento"]!.GetValue<string>().Should().Be("RNC");
        empresa["tipoComprobante"]!.GetValue<string>().Should().Be("CreditoFiscal");
        empresa["razonSocial"]!.GetValue<string>().Should().Be("Empresa API cli1, SRL");
        empresa["limiteCredito"]!.GetValue<decimal>().Should().Be(25_000m);
        empresa["saldoPendiente"]!.GetValue<decimal>().Should().Be(0m);
        empresa["creditoDisponible"]!.GetValue<decimal>().Should().Be(25_000m);
        empresa["tieneCuentasVencidas"]!.GetValue<bool>().Should().BeFalse();
    }

    [Fact]
    public async Task TC58_ClientePorId_TrasUnaVentaACredito_ReflejaSaldoYCreditoDisponible()
    {
        var datos = await _factory.SembrarAsync("cli2", limiteCredito: 10_000m, precio: 1_000m);
        var cliente = await _factory.ClienteApiAsync(NovaTechWebFactory.SupervisorEmail);
        await cliente.VenderAsync(_factory, datos, cantidad: 2, metodoPago: "Credito", autorizaEmail: NovaTechWebFactory.AdminEmail);

        var json = await (await cliente.GetAsync($"/api/clientes/{datos.ClienteId}")).JsonAsync();

        // 2 x 1,000 + ITBIS 18 % = 2,360.
        json["saldoPendiente"]!.GetValue<decimal>().Should().Be(2_360m);
        json["creditoDisponible"]!.GetValue<decimal>().Should().Be(7_640m);
    }

    [Fact]
    public async Task TC58_ClienteConCuentaVencida_LoIndica()
    {
        var datos = await _factory.SembrarAsync("cli3", limiteCredito: 10_000m);
        var cliente = await _factory.ClienteApiAsync(NovaTechWebFactory.SupervisorEmail);
        var facturaId = await cliente.VenderAsync(_factory, datos, metodoPago: "Credito", autorizaEmail: NovaTechWebFactory.AdminEmail);
        await _factory.EnContextoAsync(async ctx =>
        {
            var cuenta = ctx.CuentasPorCobrar.Single(c => c.FacturaId == facturaId);
            cuenta.FechaVencimiento = DateTime.UtcNow.Date.AddDays(-10);
            return await ctx.SaveChangesAsync();
        });

        var json = await (await cliente.GetAsync($"/api/clientes/{datos.ClienteId}")).JsonAsync();

        json["tieneCuentasVencidas"]!.GetValue<bool>().Should().BeTrue();
    }

    [Fact]
    public async Task TC58_ClienteInexistente_404()
    {
        var cliente = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);

        await (await cliente.GetAsync("/api/clientes/999999")).DebeSerProblemaAsync(HttpStatusCode.NotFound);
    }
}
