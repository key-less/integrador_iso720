using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NovaTech.Application.Validation;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;

namespace NovaTech.Tests.Integracion;

public class FlujosCrudTests : IClassFixture<NovaTechWebFactory>
{
    private static readonly int[] PesosRnc = [7, 9, 8, 6, 5, 4, 3, 2];
    private static int _secuencia;
    private readonly NovaTechWebFactory _factory;

    public FlujosCrudTests(NovaTechWebFactory factory)
    {
        _factory = factory;
    }

    private static string Html(string contenido) => WebUtility.HtmlDecode(contenido);

    private static string Unico() => Interlocked.Increment(ref _secuencia).ToString("D4");

    private static string RncValido()
    {
        var baseRnc = $"1{int.Parse(Unico()) * 7919:D7}";
        var residuo = PesosRnc.Select((peso, i) => (baseRnc[i] - '0') * peso).Sum() % 11;
        var verificador = residuo switch { 0 => 2, 1 => 1, _ => 11 - residuo };
        var rnc = baseRnc + verificador;
        DocumentoIdentidadValidator.EsRncValido(rnc).Should().BeTrue();
        return rnc;
    }

    private static Dictionary<string, string> ClienteFormulario(string rnc, string nombre, string limite = "15000") => new()
    {
        ["TipoDocumento"] = nameof(TipoDocumento.RNC),
        ["NumeroDocumento"] = rnc,
        ["NombreCompleto"] = nombre,
        ["Email"] = $"{rnc}@empresa.com",
        ["Telefono"] = "809-555-0100",
        ["LimiteCredito"] = limite
    };

    private Task<Categoria> AgregarCategoriaAsync(string nombre) => _factory.EnContextoAsync(async c =>
    {
        var categoria = new Categoria { Nombre = nombre };
        c.Categorias.Add(categoria);
        await c.SaveChangesAsync();
        return categoria;
    });

    private Task<Producto> AgregarProductoAsync(int categoriaId, string sku, string nombre, decimal precio) => _factory.EnContextoAsync(async c =>
    {
        var producto = new Producto
        {
            CategoriaId = categoriaId,
            CodigoSKU = sku,
            Nombre = nombre,
            PrecioUnitario = precio,
            CostoUnitario = 1,
            Inventario = new Inventario { CantidadStock = 10 }
        };
        c.Productos.Add(producto);
        await c.SaveChangesAsync();
        return producto;
    });

    [Fact]
    public async Task TC01_RegistrarClienteConRnc_PersisteActivoYRedirigeConAlerta()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var rnc = RncValido();

        var respuesta = await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Clientes/Create", ClienteFormulario(rnc, "Distribuidora TC01"));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        respuesta.Headers.Location!.OriginalString.Should().Be("/Clientes");
        var listado = Html(await cliente.GetStringAsync("/Clientes?Busqueda=" + rnc));
        listado.Should().Contain("Cliente creado exitosamente.").And.Contain("Distribuidora TC01");
        var guardado = await _factory.EnContextoAsync(c => c.Clientes.SingleAsync(x => x.NumeroDocumento == rnc));
        guardado.IsActive.Should().BeTrue();
        guardado.TipoDocumento.Should().Be(TipoDocumento.RNC);
    }

    [Fact]
    public async Task TC02_RegistrarClienteConRncExistente_MuestraMensajeYNoDuplica()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var rnc = RncValido();
        await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Clientes/Create", ClienteFormulario(rnc, "Original"));
        var duplicado = ClienteFormulario(rnc, "Duplicado");
        duplicado["Email"] = $"otro{rnc}@empresa.com";

        var respuesta = await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Clientes/Create", duplicado);

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        Html(await respuesta.Content.ReadAsStringAsync()).Should().Contain(MensajesNegocio.DocumentoDuplicado);
        (await _factory.EnContextoAsync(c => c.Clientes.CountAsync(x => x.NumeroDocumento == rnc))).Should().Be(1);
    }

    [Fact]
    public async Task TC03_LimiteCreditoNegativo_MuestraMensajeYNoPersiste()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var rnc = RncValido();

        var respuesta = await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Clientes/Create", ClienteFormulario(rnc, "Negativo", "-5000"));

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        Html(await respuesta.Content.ReadAsStringAsync()).Should().Contain(MensajesNegocio.LimiteCreditoNegativo);
        (await _factory.EnContextoAsync(c => c.Clientes.AnyAsync(x => x.NumeroDocumento == rnc))).Should().BeFalse();
    }

    [Fact]
    public async Task TC04_DesactivarCliente_ConservaRegistroYLoOcultaDelListadoRegular()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var rnc = RncValido();
        var nombre = $"Desactivable TC04 {Unico()}";
        await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Clientes/Create", ClienteFormulario(rnc, nombre));
        var creado = await _factory.EnContextoAsync(c => c.Clientes.SingleAsync(x => x.NumeroDocumento == rnc));

        var respuesta = await NovaTechWebFactory.EnviarFormularioAsync(cliente, $"/Clientes/ToggleStatus/{creado.Id}", new Dictionary<string, string>());

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        var guardado = await _factory.EnContextoAsync(c => c.Clientes.IgnoreQueryFilters().SingleAsync(x => x.Id == creado.Id));
        guardado.IsActive.Should().BeFalse();
        Html(await cliente.GetStringAsync("/Clientes?Busqueda=" + rnc)).Should().NotContain(nombre);
        Html(await cliente.GetStringAsync($"/Clientes?Busqueda={rnc}&Estado=Inactivos")).Should().Contain(nombre);
        Html(await cliente.GetStringAsync($"/Clientes?Busqueda={rnc}&Estado=Todos")).Should().Contain(nombre);
    }

    [Fact]
    public async Task ClientesIndex_EstadoTodos_SeConservaEnElPaginador()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var prefijo = $"EstadoPag{Unico()}";
        await _factory.EnContextoAsync(async c =>
        {
            c.Clientes.AddRange(Enumerable.Range(1, 12).Select(i => new Cliente
            {
                TipoDocumento = TipoDocumento.Pasaporte,
                NumeroDocumento = $"{prefijo}-{i:D2}",
                NombreCompleto = $"{prefijo} Cliente {i:D2}",
                Email = $"{prefijo}{i}@test.com",
                Telefono = "809-555-0100"
            }));
            return await c.SaveChangesAsync();
        });

        var pagina1 = Html(await cliente.GetStringAsync($"/Clientes?Busqueda={prefijo}&Estado=Todos"));

        Regex.IsMatch(pagina1, $"href=\"[^\"]*Busqueda={prefijo}[^\"]*Estado=Todos[^\"]*Pagina=2").Should().BeTrue();
        pagina1.Should().Contain("<option selected=\"selected\" value=\"Todos\">");
    }

    [Fact]
    public async Task TC05_RegistrarProductoConSkuUnico_CreaInventarioEnCero()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var categoria = await AgregarCategoriaAsync($"Servidores {Unico()}");
        var sku = $"SKU-TC05-{Unico()}";

        var respuesta = await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Productos/Create", new Dictionary<string, string>
        {
            ["CategoriaId"] = categoria.Id.ToString(),
            ["CodigoSKU"] = sku,
            ["Nombre"] = "Servidor Rack",
            ["PrecioUnitario"] = "2500",
            ["CostoUnitario"] = "1800",
            ["StockMinimo"] = "2"
        });

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        respuesta.Headers.Location!.OriginalString.Should().Be("/Productos");
        var producto = await _factory.EnContextoAsync(c => c.Productos.Include(p => p.Inventario).SingleAsync(p => p.CodigoSKU == sku));
        producto.Inventario.Should().NotBeNull();
        producto.Inventario!.CantidadStock.Should().Be(0);
    }

    [Fact]
    public async Task TC06_PrecioMenorQueCosto_MuestraMensajeYNoPersiste()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var categoria = await AgregarCategoriaAsync($"Accesorios {Unico()}");
        var sku = $"SKU-TC06-{Unico()}";

        var respuesta = await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Productos/Create", new Dictionary<string, string>
        {
            ["CategoriaId"] = categoria.Id.ToString(),
            ["CodigoSKU"] = sku,
            ["Nombre"] = "Cable",
            ["PrecioUnitario"] = "100",
            ["CostoUnitario"] = "150",
            ["StockMinimo"] = "5"
        });

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        Html(await respuesta.Content.ReadAsStringAsync()).Should().Contain(MensajesNegocio.PrecioMenorQueCosto);
        (await _factory.EnContextoAsync(c => c.Productos.AnyAsync(p => p.CodigoSKU == sku))).Should().BeFalse();
    }

    [Fact]
    public async Task TC07_BuscarPorSkuExacto_RetornaSoloEseProducto()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var categoria = await AgregarCategoriaAsync($"Servidores TC07 {Unico()}");
        await AgregarProductoAsync(categoria.Id, "SKU-SRV-01", "Servidor Torre", 4000);
        await AgregarProductoAsync(categoria.Id, "SKU-SRV-011", "Servidor Blade", 9000);

        var html = Html(await cliente.GetStringAsync("/Productos?TerminoBusqueda=sku-srv-01"));

        html.Should().Contain("Servidor Torre").And.NotContain("Servidor Blade");
    }

    [Fact]
    public async Task TC08_BusquedaCombinada_FiltraCategoriaYRango()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var redes = await AgregarCategoriaAsync($"Redes TC08 {Unico()}");
        var otra = await AgregarCategoriaAsync($"Otra TC08 {Unico()}");
        await AgregarProductoAsync(redes.Id, $"R-{Unico()}", "Router Dentro", 980);
        await AgregarProductoAsync(redes.Id, $"R-{Unico()}", "Switch Caro", 5600);
        await AgregarProductoAsync(otra.Id, $"O-{Unico()}", "Monitor Ajeno", 900);

        var html = Html(await cliente.GetStringAsync($"/Productos?CategoriaId={redes.Id}&PrecioMinimo=500&PrecioMaximo=3000"));

        html.Should().Contain("Router Dentro").And.NotContain("Switch Caro").And.NotContain("Monitor Ajeno");
    }

    [Fact]
    public async Task TC09_DesactivarCategoriaConProductos_MuestraAlertaYQuedaActiva()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var categoria = await AgregarCategoriaAsync($"Protegida {Unico()}");
        await AgregarProductoAsync(categoria.Id, $"SKU-TC09-{Unico()}", "Producto Vinculado", 50);

        var respuesta = await NovaTechWebFactory.EnviarFormularioAsync(cliente, $"/Categorias/ToggleStatus/{categoria.Id}", new Dictionary<string, string>());

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        respuesta.Headers.Location!.OriginalString.Should().Be("/Categorias");
        Html(await cliente.GetStringAsync("/Categorias")).Should().Contain(MensajesNegocio.CategoriaConProductos);
        (await _factory.EnContextoAsync(c => c.Categorias.SingleAsync(x => x.Id == categoria.Id))).IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task ClientesIndex_PaginaYConservaBusquedaEnElPaginador()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var prefijo = $"Paginado{Unico()}";
        await _factory.EnContextoAsync(async c =>
        {
            c.Clientes.AddRange(Enumerable.Range(1, 12).Select(i => new Cliente
            {
                TipoDocumento = TipoDocumento.Pasaporte,
                NumeroDocumento = $"{prefijo}-{i:D2}",
                NombreCompleto = $"{prefijo} Cliente {i:D2}",
                Email = $"{prefijo}{i}@test.com",
                Telefono = "809-555-0100"
            }));
            return await c.SaveChangesAsync();
        });

        var pagina1 = Html(await cliente.GetStringAsync($"/Clientes?Busqueda={prefijo}"));
        var pagina2 = Html(await cliente.GetStringAsync($"/Clientes?Busqueda={prefijo}&Pagina=2"));

        Regex.Matches(pagina1, $"{prefijo} Cliente \\d\\d").Select(m => m.Value).Distinct().Should().HaveCount(10);
        pagina1.Should().Contain($"Busqueda={prefijo}&Pagina=2").And.Contain("12");
        pagina2.Should().Contain($"{prefijo} Cliente 11").And.Contain($"{prefijo} Cliente 12").And.NotContain($"{prefijo} Cliente 01");
    }

    [Fact]
    public async Task ProductosIndex_PaginadorConservaFiltros()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var categoria = await AgregarCategoriaAsync($"Paginada {Unico()}");
        for (var i = 1; i <= 12; i++)
        {
            await AgregarProductoAsync(categoria.Id, $"PG-{Unico()}", $"Pag Producto {i:D2}", 10 + i);
        }

        var html = Html(await cliente.GetStringAsync($"/Productos?CategoriaId={categoria.Id}"));

        html.Should().Contain($"CategoriaId={categoria.Id}").And.Contain("PaginaActual=2");
        Regex.IsMatch(html, $"href=\"[^\"]*CategoriaId={categoria.Id}[^\"]*PaginaActual=2").Should().BeTrue();
    }

    [Theory]
    [InlineData("/Categorias")]
    [InlineData("/Usuarios")]
    public async Task Listados_TienenBuscadorYEstado(string ruta)
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);

        var html = await cliente.GetStringAsync(ruta);

        html.Should().Contain("name=\"Busqueda\"").And.Contain("name=\"Estado\"");
    }

    [Fact]
    public async Task UsuariosIndex_BusquedaPorEmail_FiltraResultados()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);

        var html = await cliente.GetStringAsync("/Usuarios?Busqueda=vendedor%40test");

        html.Should().Contain(NovaTechWebFactory.VendedorEmail).And.NotContain(NovaTechWebFactory.InactivoEmail);
    }

    [Fact]
    public async Task CategoriasDetails_MuestraFichaConConteoDeProductos()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var categoria = await AgregarCategoriaAsync($"Detalle {Unico()}");
        await AgregarProductoAsync(categoria.Id, $"DT-{Unico()}", "Producto Detalle", 30);

        var respuesta = await cliente.GetAsync($"/Categorias/Details/{categoria.Id}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = Html(await respuesta.Content.ReadAsStringAsync());
        html.Should().Contain(categoria.Nombre).And.Contain("Productos activos");
        html.Should().Contain($"href=\"/Categorias/Edit/{categoria.Id}\"");
    }

    [Fact]
    public async Task UsuariosDetails_AdministradorVeFichaSinHash()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);
        var vendedor = await _factory.EnContextoAsync(c => c.Usuarios.SingleAsync(u => u.Email == NovaTechWebFactory.VendedorEmail));

        var respuesta = await cliente.GetAsync($"/Usuarios/Details/{vendedor.Id}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = Html(await respuesta.Content.ReadAsStringAsync());
        html.Should().Contain(NovaTechWebFactory.NombreVendedor).And.Contain(NovaTechWebFactory.VendedorEmail).And.Contain("Vendedor");
        html.Should().NotContain(vendedor.PasswordHash);
    }
}
