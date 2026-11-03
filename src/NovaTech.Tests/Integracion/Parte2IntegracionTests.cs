using System.Net;
using Microsoft.EntityFrameworkCore;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;

namespace NovaTech.Tests.Integracion;

public class Parte2IntegracionTests : IClassFixture<NovaTechWebFactory>
{
    private readonly NovaTechWebFactory _factory;

    public Parte2IntegracionTests(NovaTechWebFactory factory)
    {
        _factory = factory;
    }

    private async Task<(int ClienteId, int ProductoId)> SembrarAsync(string sufijo, int stock = 10)
    {
        return await _factory.EnContextoAsync(async ctx =>
        {
            var cat = new Categoria { Nombre = "Cat " + sufijo };
            var prod = new Producto { Categoria = cat, CodigoSKU = "HTTP-" + sufijo, Nombre = "Producto " + sufijo, PrecioUnitario = 100m, CostoUnitario = 40m, Inventario = new Inventario { CantidadStock = stock } };
            var cli = new Cliente { NumeroDocumento = "D" + sufijo, TipoDocumento = TipoDocumento.Pasaporte, NombreCompleto = "Cliente " + sufijo, Email = sufijo + "@t.com", Telefono = "1", LimiteCredito = 10_000m };
            ctx.AddRange(prod, cli);
            await ctx.SaveChangesAsync();
            return (cli.Id, prod.Id);
        });
    }

    private static Dictionary<string, string> FormularioVenta(int clienteId, int productoId, int cantidad, Guid clave, string pago = "Efectivo") => new()
    {
        ["ClaveOperacion"] = clave.ToString(),
        ["ClienteId"] = clienteId.ToString(),
        ["MetodoPago"] = pago,
        ["DiasCredito"] = "30",
        ["Lineas[0].ProductoId"] = productoId.ToString(),
        ["Lineas[0].Cantidad"] = cantidad.ToString(),
        ["Lineas[0].DescuentoPorcentaje"] = "0"
    };

    [Theory]
    [InlineData("/Facturacion/CuentasPorCobrar")]
    [InlineData("/Reportes/CuentasPorCobrar")]
    [InlineData("/Permisos")]
    [InlineData("/Usuarios")]
    public async Task Vendedor_NoPuedeAccederAZonasDeSupervision(string ruta)
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);

        var respuesta = await cliente.GetAsync(ruta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        respuesta.Headers.Location!.OriginalString.Should().StartWith("https://localhost/Account/AccessDenied");
    }

    [Theory]
    [InlineData("/Ventas/Create")]
    [InlineData("/Ventas")]
    [InlineData("/Facturacion")]
    [InlineData("/Inventario")]
    [InlineData("/Reportes")]
    [InlineData("/Reportes/Ventas")]
    [InlineData("/Reportes/Inventario")]
    [InlineData("/Reportes/ProductosVendidos")]
    public async Task Vendedor_PuedeUsarSusModulos(string ruta)
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);

        (await cliente.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("/Facturacion/CuentasPorCobrar")]
    [InlineData("/Reportes/CuentasPorCobrar")]
    [InlineData("/Permisos")]
    public async Task SinSesion_RedirigeALogin(string ruta)
    {
        var respuesta = await _factory.CrearCliente().GetAsync(ruta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        respuesta.Headers.Location!.OriginalString.Should().Contain("/Account/Login");
    }

    [Fact]
    public async Task Supervisor_NoPuedeDesactivarClientesNiGestionarUsuarios()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);
        var (clienteId, _) = await SembrarAsync("sup1");

        var toggle = await NovaTechWebFactory.EnviarFormularioAsync(cliente, $"/Clientes/ToggleStatus/{clienteId}", new Dictionary<string, string>());
        var usuarios = await cliente.GetAsync("/Usuarios");

        toggle.StatusCode.Should().Be(HttpStatusCode.Redirect);
        toggle.Headers.Location!.OriginalString.Should().Contain("AccessDenied");
        usuarios.Headers.Location!.OriginalString.Should().Contain("AccessDenied");
        (await _factory.EnContextoAsync(c => c.Clientes.AnyAsync(x => x.Id == clienteId && x.IsActive))).Should().BeTrue();
    }

    [Fact]
    public async Task VentaPorFormulario_DescuentaInventarioYCreaFactura()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var (clienteId, productoId) = await SembrarAsync("venta1");

        var respuesta = await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Ventas/Create", FormularioVenta(clienteId, productoId, 3, Guid.NewGuid()));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        respuesta.Headers.Location!.OriginalString.Should().Contain("/Ventas/Details/");
        (await _factory.EnContextoAsync(c => c.Inventarios.Where(i => i.ProductoId == productoId).Select(i => i.CantidadStock).SingleAsync())).Should().Be(7);
        (await _factory.EnContextoAsync(c => c.Facturas.CountAsync(f => f.Venta.ClienteId == clienteId))).Should().Be(1);
    }

    [Fact]
    public async Task DobleEnvioConLaMismaClave_NoDuplicaLaVenta()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var (clienteId, productoId) = await SembrarAsync("doble1");
        var clave = Guid.NewGuid();

        await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Ventas/Create", FormularioVenta(clienteId, productoId, 1, clave));
        await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Ventas/Create", FormularioVenta(clienteId, productoId, 1, clave));

        (await _factory.EnContextoAsync(c => c.Ventas.CountAsync(v => v.ClienteId == clienteId))).Should().Be(1);
        (await _factory.EnContextoAsync(c => c.Inventarios.Where(i => i.ProductoId == productoId).Select(i => i.CantidadStock).SingleAsync())).Should().Be(9);
    }

    [Fact]
    public async Task VentaSuperiorALaExistencia_SeRechazaYElInventarioNoCambia()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var (clienteId, productoId) = await SembrarAsync("stock1", stock: 2);

        var respuesta = await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Ventas/Create", FormularioVenta(clienteId, productoId, 5, Guid.NewGuid()));

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync()).Should().Contain("Existencia insuficiente");
        (await _factory.EnContextoAsync(c => c.Ventas.CountAsync(v => v.ClienteId == clienteId))).Should().Be(0);
        (await _factory.EnContextoAsync(c => c.Inventarios.Where(i => i.ProductoId == productoId).Select(i => i.CantidadStock).SingleAsync())).Should().Be(2);
    }

    [Fact]
    public async Task VentaConCantidadInvalida_FallaLaValidacionDeServidor()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var (clienteId, productoId) = await SembrarAsync("valid1");

        var respuesta = await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Ventas/Create", FormularioVenta(clienteId, productoId, -4, Guid.NewGuid()));

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await respuesta.Content.ReadAsStringAsync()).Should().Contain("La cantidad debe estar entre 1 y 9999");
        (await _factory.EnContextoAsync(c => c.Ventas.CountAsync(v => v.ClienteId == clienteId))).Should().Be(0);
    }

    [Fact]
    public async Task VendedorNoPuedeVerLaVentaDeOtroPorUrlDirecta()
    {
        var supervisor = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);
        var vendedor = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var (clienteId, productoId) = await SembrarAsync("idor1");
        await NovaTechWebFactory.EnviarFormularioAsync(supervisor, "/Ventas/Create", FormularioVenta(clienteId, productoId, 1, Guid.NewGuid()));
        var ventaId = await _factory.EnContextoAsync(c => c.Ventas.Where(v => v.ClienteId == clienteId).Select(v => v.Id).SingleAsync());

        (await supervisor.GetAsync($"/Ventas/Details/{ventaId}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await vendedor.GetAsync($"/Ventas/Details/{ventaId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("Pdf", "application/pdf")]
    [InlineData("Excel", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    public async Task ExportarReporte_DevuelveArchivoYRegistraAuditoria(string formato, string tipo)
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);

        var respuesta = await cliente.GetAsync($"/Reportes/Inventario?formato={formato}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be(tipo);
        (await respuesta.Content.ReadAsByteArrayAsync()).Length.Should().BeGreaterThan(500);
        (await _factory.EnContextoAsync(c => c.RegistrosAuditoria.AnyAsync(a => a.Accion == "ReporteExportado" && a.EntidadId == "Inventario"))).Should().BeTrue();
    }

    [Fact]
    public async Task ReporteConRangoInvalido_MuestraErrorYNoGeneraDatos()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);

        var respuesta = await cliente.GetAsync("/Reportes/Ventas?Desde=2026-10-31&Hasta=2026-10-01");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await respuesta.Content.ReadAsStringAsync()).Should().Contain("La fecha inicial no puede ser posterior");
    }

    [Fact]
    public async Task LasRespuestasIncluyenEncabezadosDeSeguridad()
    {
        var respuesta = await _factory.CrearCliente().GetAsync("/Account/Login");

        respuesta.Headers.GetValues("X-Content-Type-Options").Should().Contain("nosniff");
        respuesta.Headers.GetValues("X-Frame-Options").Should().Contain("DENY");
        respuesta.Headers.GetValues("Content-Security-Policy").Single().Should().Contain("frame-ancestors 'none'").And.NotContain("script-src 'self' 'unsafe-inline'");
    }
}
