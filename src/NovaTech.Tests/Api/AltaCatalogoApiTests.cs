using System.Net;
using System.Net.Http.Json;
using NovaTech.Domain.Entities;
using NovaTech.Tests.Integracion;

namespace NovaTech.Tests.Api;

/// <summary><c>POST /api/clientes</c> y <c>POST /api/productos</c>: alta, permisos, validación y duplicados.</summary>
public class AltaCatalogoApiTests : IClassFixture<NovaTechWebFactory>
{
    private readonly NovaTechWebFactory _factory;

    public AltaCatalogoApiTests(NovaTechWebFactory factory)
    {
        _factory = factory;
    }

    private static object Cliente(string sufijo, string tipo = "Pasaporte", string? documento = null) => new
    {
        tipoDocumento = tipo,
        numeroDocumento = documento ?? "PX" + sufijo,
        nombre = "Cliente Alta " + sufijo,
        razonSocial = "Cliente Alta " + sufijo + ", SRL",
        email = sufijo + "@alta-api.com",
        telefono = "809-555-0120",
        direccion = "Calle " + sufijo,
        limiteCredito = 15_000m
    };

    private static object Producto(int categoriaId, string sku, decimal precio = 900m, decimal costo = 500m) => new
    {
        categoriaId,
        sku,
        nombre = "Producto Alta " + sku,
        descripcion = "Descripción " + sku,
        precio,
        costo,
        stockMinimo = 3
    };

    private Task<int> CategoriaAsync(string nombre, bool activa = true) =>
        _factory.EnContextoAsync(async ctx =>
        {
            var categoria = new Categoria { Nombre = nombre };
            ctx.Categorias.Add(categoria);
            await ctx.SaveChangesAsync();
            if (!activa)
            {
                // SaveChanges fuerza IsActive = true en las altas: se desactiva en un segundo paso.
                categoria.IsActive = false;
                await ctx.SaveChangesAsync();
            }
            return categoria.Id;
        });

    [Fact]
    public async Task TC220_CrearCliente_Vendedor_201ConLocationYCreditoInicial()
    {
        var api = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);

        var respuesta = await api.PostAsJsonAsync("/api/clientes", Cliente("c1"));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Created, await respuesta.Content.ReadAsStringAsync());
        var json = await respuesta.JsonAsync();
        var id = json["id"]!.GetValue<int>();
        respuesta.Headers.Location!.ToString().Should().Be($"/api/clientes/{id}");
        json["nombre"]!.GetValue<string>().Should().Be("Cliente Alta c1");
        json["tipoDocumento"]!.GetValue<string>().Should().Be("Pasaporte");
        json["limiteCredito"]!.GetValue<decimal>().Should().Be(15_000m);
        json["saldoPendiente"]!.GetValue<decimal>().Should().Be(0m);
        json["creditoDisponible"]!.GetValue<decimal>().Should().Be(15_000m);

        var guardado = await _factory.EnContextoAsync(ctx => Task.FromResult(ctx.Clientes.Single(c => c.Id == id)));
        guardado.IsActive.Should().BeTrue();
        guardado.Email.Should().Be("c1@alta-api.com");

        (await api.GetAsync($"/api/clientes/{id}")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task TC221_CrearCliente_DocumentoOEmailRepetido_409SinDuplicar()
    {
        var api = await _factory.ClienteApiAsync(NovaTechWebFactory.SupervisorEmail);
        (await api.PostAsJsonAsync("/api/clientes", Cliente("c2"))).StatusCode.Should().Be(HttpStatusCode.Created);

        var mismoDocumento = await api.PostAsJsonAsync("/api/clientes", new
        {
            tipoDocumento = "Pasaporte",
            numeroDocumento = "PXc2",
            nombre = "Otro",
            email = "otro.c2@alta-api.com",
            telefono = "809-555-0121"
        });
        var mismoEmail = await api.PostAsJsonAsync("/api/clientes", new
        {
            tipoDocumento = "Pasaporte",
            numeroDocumento = "PXc2b",
            nombre = "Otro",
            email = "c2@alta-api.com",
            telefono = "809-555-0121"
        });

        await mismoDocumento.DebeSerProblemaAsync(HttpStatusCode.Conflict, "Duplicado");
        await mismoEmail.DebeSerProblemaAsync(HttpStatusCode.Conflict, "Duplicado");
        (await _factory.EnContextoAsync(ctx => Task.FromResult(ctx.Clientes.Count(c => c.NumeroDocumento.StartsWith("PXc2")))))
            .Should().Be(1);
    }

    [Theory]
    [InlineData("RNC", "123456789", "numeroDocumento")]
    [InlineData("Cedula", "0012345678", "numeroDocumento")]
    [InlineData("99", "PX-enum", "tipoDocumento")]
    public async Task TC222_CrearCliente_DocumentoInvalido_400ConElCampo(string tipo, string documento, string campo)
    {
        var api = await _factory.ClienteApiAsync(NovaTechWebFactory.AdminEmail);
        object cuerpo = int.TryParse(tipo, out var numero)
            ? new { tipoDocumento = numero, numeroDocumento = documento, nombre = "X", email = "x.c3@alta-api.com", telefono = "809-555-0122" }
            : new { tipoDocumento = tipo, numeroDocumento = documento, nombre = "X", email = "x.c3@alta-api.com", telefono = "809-555-0122" };

        var problema = await (await api.PostAsJsonAsync("/api/clientes", cuerpo)).DebeSerProblemaAsync(HttpStatusCode.BadRequest);

        problema["errors"]!.AsObject().Select(e => e.Key).Should().Contain(k => k.Equals(campo, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task TC222_CrearCliente_SinCamposObligatorios_400ConCadaCampo()
    {
        var api = await _factory.ClienteApiAsync(NovaTechWebFactory.AdminEmail);

        var problema = await (await api.PostAsJsonAsync("/api/clientes", new { limiteCredito = -1 }))
            .DebeSerProblemaAsync(HttpStatusCode.BadRequest);

        problema["errors"]!.AsObject().Select(e => e.Key.ToLowerInvariant())
            .Should().Contain(["tipodocumento", "numerodocumento", "nombre", "email", "telefono", "limitecredito"]);
    }

    [Fact]
    public async Task TC223_CrearCliente_RolSinPermiso_403SinCrear()
    {
        var almacen = await _factory.UsuarioConRolAsync(ApiPrueba.RolAlmacen);
        var api = await _factory.ClienteApiAsync(almacen);

        var respuesta = await api.PostAsJsonAsync("/api/clientes", Cliente("c4"));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _factory.EnContextoAsync(ctx => Task.FromResult(ctx.Clientes.Any(c => c.NumeroDocumento == "PXc4")))).Should().BeFalse();
    }

    [Fact]
    public async Task TC224_CrearProducto_Supervisor_201SinCostoYConStockCero()
    {
        var categoriaId = await CategoriaAsync("Cat Alta p1");
        var api = await _factory.ClienteApiAsync(NovaTechWebFactory.SupervisorEmail);

        var respuesta = await api.PostAsJsonAsync("/api/productos", Producto(categoriaId, "ALTA-P1"));

        var cuerpo = await respuesta.Content.ReadAsStringAsync();
        respuesta.StatusCode.Should().Be(HttpStatusCode.Created, cuerpo);
        cuerpo.Should().NotContainEquivalentOf("costo", "el costo es un dato interno");
        var json = await respuesta.JsonAsync();
        var id = json["id"]!.GetValue<int>();
        respuesta.Headers.Location!.ToString().Should().Be($"/api/productos/{id}");
        json["sku"]!.GetValue<string>().Should().Be("ALTA-P1");
        json["categoria"]!.GetValue<string>().Should().Be("Cat Alta p1");
        json["precio"]!.GetValue<decimal>().Should().Be(900m);
        json["stock"]!.GetValue<int>().Should().Be(0);
        json["stockMinimo"]!.GetValue<int>().Should().Be(3);
        json["activo"]!.GetValue<bool>().Should().BeTrue();

        var costo = await _factory.EnContextoAsync(ctx => Task.FromResult(ctx.Productos.Single(p => p.Id == id).CostoUnitario));
        costo.Should().Be(500m);
    }

    [Fact]
    public async Task TC225_CrearProducto_SkuRepetido409_CategoriaInactiva422_PrecioBajoCosto422()
    {
        var activa = await CategoriaAsync("Cat Alta p2");
        var inactiva = await CategoriaAsync("Cat Alta p2 inactiva", activa: false);
        var api = await _factory.ClienteApiAsync(NovaTechWebFactory.AdminEmail);
        (await api.PostAsJsonAsync("/api/productos", Producto(activa, "ALTA-P2"))).StatusCode.Should().Be(HttpStatusCode.Created);

        await (await api.PostAsJsonAsync("/api/productos", Producto(activa, "ALTA-P2")))
            .DebeSerProblemaAsync(HttpStatusCode.Conflict, "Duplicado");
        await (await api.PostAsJsonAsync("/api/productos", Producto(inactiva, "ALTA-P2B")))
            .DebeSerProblemaAsync(HttpStatusCode.UnprocessableEntity, "CategoriaNoDisponible");
        await (await api.PostAsJsonAsync("/api/productos", Producto(999_999, "ALTA-P2C")))
            .DebeSerProblemaAsync(HttpStatusCode.UnprocessableEntity, "CategoriaNoDisponible");
        await (await api.PostAsJsonAsync("/api/productos", Producto(activa, "ALTA-P2D", precio: 100m, costo: 200m)))
            .DebeSerProblemaAsync(HttpStatusCode.UnprocessableEntity, "PrecioMenorQueCosto");

        (await _factory.EnContextoAsync(ctx => Task.FromResult(ctx.Productos.Count(p => p.CodigoSKU.StartsWith("ALTA-P2")))))
            .Should().Be(1);
    }

    [Fact]
    public async Task TC226_CrearProducto_VendedorSinPermiso403_YCamposFaltantes400()
    {
        var categoriaId = await CategoriaAsync("Cat Alta p3");
        var vendedor = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);
        var admin = await _factory.ClienteApiAsync(NovaTechWebFactory.AdminEmail);

        var sinPermiso = await vendedor.PostAsJsonAsync("/api/productos", Producto(categoriaId, "ALTA-P3"));
        var incompleto = await admin.PostAsJsonAsync("/api/productos", new { precio = 0 });

        sinPermiso.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var problema = await incompleto.DebeSerProblemaAsync(HttpStatusCode.BadRequest);
        problema["errors"]!.AsObject().Select(e => e.Key.ToLowerInvariant())
            .Should().Contain(["categoriaid", "sku", "nombre", "precio", "costo"]);
        (await _factory.EnContextoAsync(ctx => Task.FromResult(ctx.Productos.Any(p => p.CodigoSKU == "ALTA-P3")))).Should().BeFalse();
    }

    [Fact]
    public async Task TC226_CrearSinToken_401()
    {
        var anonimo = _factory.CrearCliente();

        (await anonimo.PostAsJsonAsync("/api/clientes", Cliente("c5"))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonimo.PostAsJsonAsync("/api/productos", Producto(1, "ALTA-P4"))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TC227_ListarCategorias_SoloActivasOrdenadas_YSinPermiso403()
    {
        var zeta = await CategoriaAsync("Zeta Alta cat");
        var alfa = await CategoriaAsync("Alfa Alta cat");
        var inactiva = await CategoriaAsync("Inactiva Alta cat", activa: false);
        var vendedor = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);
        var facturacion = await _factory.ClienteApiAsync(await _factory.UsuarioConRolAsync(ApiPrueba.RolFacturacion));

        var respuesta = await vendedor.GetAsync("/api/categorias");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var categorias = (await respuesta.JsonAsync()).AsArray()
            .Select(c => (Id: c!["id"]!.GetValue<int>(), Nombre: c["nombre"]!.GetValue<string>()))
            .ToList();
        categorias.Select(c => c.Id).Should().Contain([zeta, alfa]).And.NotContain(inactiva);
        categorias.Select(c => c.Nombre).Should().BeInAscendingOrder(StringComparer.CurrentCultureIgnoreCase);
        (await facturacion.GetAsync("/api/categorias")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
