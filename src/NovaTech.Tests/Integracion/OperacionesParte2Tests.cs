using System.Net;
using Microsoft.EntityFrameworkCore;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;

namespace NovaTech.Tests.Integracion;

public class OperacionesParte2Tests : IClassFixture<NovaTechWebFactory>
{
    private const string ClaveNueva = "OtraClave2026#";
    private readonly NovaTechWebFactory _factory;

    public OperacionesParte2Tests(NovaTechWebFactory factory)
    {
        _factory = factory;
    }

    private Task<(int ClienteId, int ProductoId)> SembrarAsync(string sufijo, int stock) => _factory.EnContextoAsync(async ctx =>
    {
        var producto = new Producto { Categoria = new Categoria { Nombre = "Cat " + sufijo }, CodigoSKU = "OP-" + sufijo, Nombre = "Producto " + sufijo, PrecioUnitario = 100m, CostoUnitario = 40m, Inventario = new Inventario { CantidadStock = stock } };
        var clienteVenta = new Cliente { NumeroDocumento = "OP" + sufijo, TipoDocumento = TipoDocumento.Pasaporte, NombreCompleto = "Cliente " + sufijo, Email = sufijo + "@op.com", Telefono = "1", LimiteCredito = 10_000m };
        ctx.AddRange(producto, clienteVenta);
        await ctx.SaveChangesAsync();
        return (clienteVenta.Id, producto.Id);
    });

    private Task<int> ExistenciaAsync(int productoId) => _factory.EnContextoAsync(ctx =>
        ctx.Inventarios.AsNoTracking().Where(i => i.ProductoId == productoId).Select(i => i.CantidadStock).SingleAsync());

    private static Dictionary<string, string> Movimiento(int productoId, string tipo, int cantidad) => new()
    {
        ["ProductoId"] = productoId.ToString(),
        ["Tipo"] = tipo,
        ["Cantidad"] = cantidad.ToString(),
        ["Motivo"] = "Prueba HTTP"
    };

    private static async Task<int> VenderAsync(HttpClient cliente, int clienteId, int productoId, int cantidad)
    {
        var respuesta = await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Ventas/Create", new Dictionary<string, string>
        {
            ["ClaveOperacion"] = Guid.NewGuid().ToString(),
            ["ClienteId"] = clienteId.ToString(),
            ["MetodoPago"] = "Efectivo",
            ["DiasCredito"] = "30",
            ["Lineas[0].ProductoId"] = productoId.ToString(),
            ["Lineas[0].Cantidad"] = cantidad.ToString(),
            ["Lineas[0].DescuentoPorcentaje"] = "0"
        });
        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        return int.Parse(respuesta.Headers.Location!.OriginalString.Split('/').Last());
    }

    [Fact]
    public async Task TC47_Almacen_RegistraEntradaYVeMovimientos()
    {
        await _factory.AgregarRolConUsuarioAsync(RolesSistema.Almacen, "almacen.op@test.com");
        var (_, productoId) = await SembrarAsync("alm1", 0);
        var cliente = await _factory.CrearClienteAutenticadoAsync("almacen.op@test.com");

        (await cliente.GetAsync($"/Inventario/Movimiento/{productoId}")).StatusCode.Should().Be(HttpStatusCode.OK);
        var respuesta = await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Inventario/Movimiento", Movimiento(productoId, "Entrada", 12));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        (await ExistenciaAsync(productoId)).Should().Be(12);
        var movimientos = await cliente.GetStringAsync("/Inventario/Movimientos");
        movimientos.Should().Contain("OP-alm1");
        (await cliente.GetStringAsync("/Inventario")).Should().Contain($"href=\"/Inventario/Movimiento/{productoId}\"");
        (await cliente.GetStringAsync("/")).Should().Contain("href=\"/Inventario/Movimientos\"");
    }

    [Fact]
    public async Task TC47_Vendedor_NoPuedeMoverInventario()
    {
        var (_, productoId) = await SembrarAsync("ven1", 5);
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);

        var post = await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Inventario/Movimiento", Movimiento(productoId, "Entrada", 100));

        post.Headers.Location!.OriginalString.Should().Contain("/Account/AccessDenied");
        (await ExistenciaAsync(productoId)).Should().Be(5);
        (await cliente.GetAsync("/Inventario/Movimientos")).Headers.Location!.OriginalString.Should().Contain("/Account/AccessDenied");
        (await cliente.GetStringAsync("/Inventario")).Should().NotContain("/Inventario/Movimiento/");
    }

    [Fact]
    public async Task TC48_SalidaExcesiva_MuestraErrorSinCambios()
    {
        var (_, productoId) = await SembrarAsync("sal1", 2);
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);

        var respuesta = await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Inventario/Movimiento", Movimiento(productoId, "Salida", 3));

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync()).Should().Contain("Existencia insuficiente");
        (await ExistenciaAsync(productoId)).Should().Be(2);
    }

    [Fact]
    public async Task TC49_Supervisor_AnulaVentaYElInventarioVuelve()
    {
        var (clienteId, productoId) = await SembrarAsync("anu1", 10);
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);
        var ventaId = await VenderAsync(cliente, clienteId, productoId, 4);
        (await ExistenciaAsync(productoId)).Should().Be(6);
        (await cliente.GetStringAsync($"/Ventas/Details/{ventaId}")).Should().Contain($"action=\"/Ventas/Anular/{ventaId}\"");

        var respuesta = await NovaTechWebFactory.EnviarFormularioAsync(cliente, $"/Ventas/Anular/{ventaId}", new Dictionary<string, string> { ["motivo"] = "Error" });

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        (await ExistenciaAsync(productoId)).Should().Be(10);
        (await cliente.GetStringAsync($"/Ventas/Details/{ventaId}")).Should().NotContain($"action=\"/Ventas/Anular/{ventaId}\"");
    }

    [Fact]
    public async Task TC49_Vendedor_NoPuedeAnular()
    {
        var (clienteId, productoId) = await SembrarAsync("anu2", 10);
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var ventaId = await VenderAsync(cliente, clienteId, productoId, 1);
        (await cliente.GetStringAsync($"/Ventas/Details/{ventaId}")).Should().NotContain("/Ventas/Anular/");

        var respuesta = await NovaTechWebFactory.EnviarFormularioAsync(cliente, $"/Ventas/Anular/{ventaId}", new Dictionary<string, string> { ["motivo"] = "Intento" });

        respuesta.Headers.Location!.OriginalString.Should().Contain("/Account/AccessDenied");
        (await ExistenciaAsync(productoId)).Should().Be(9);
    }

    [Fact]
    public async Task TC52_Usuario_CambiaSuPropiaClave()
    {
        const string email = "cambio.op@test.com";
        await _factory.AgregarVendedorAsync(email);
        var cliente = await _factory.CrearClienteAutenticadoAsync(email);
        (await cliente.GetStringAsync("/")).Should().Contain("href=\"/Account/CambiarPassword\"");

        var respuesta = await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Account/CambiarPassword", new Dictionary<string, string>
        {
            ["PasswordActual"] = NovaTechWebFactory.Password,
            ["PasswordNueva"] = ClaveNueva,
            ["ConfirmarPassword"] = ClaveNueva
        });

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        (await NovaTechWebFactory.IniciarSesionAsync(_factory.CrearCliente(), email, ClaveNueva)).StatusCode.Should().Be(HttpStatusCode.Redirect);
        (await NovaTechWebFactory.IniciarSesionAsync(_factory.CrearCliente(), email, NovaTechWebFactory.Password)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task TC54_Administrador_RestableceClave_Vendedor_No()
    {
        const string email = "reset.op@test.com";
        var usuario = await _factory.AgregarVendedorAsync(email);
        var campos = new Dictionary<string, string> { ["Id"] = usuario.Id.ToString(), ["PasswordNueva"] = ClaveNueva, ["ConfirmarPassword"] = ClaveNueva };

        var vendedor = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        (await NovaTechWebFactory.EnviarFormularioAsync(vendedor, "/Usuarios/RestablecerPassword", campos)).Headers.Location!.OriginalString.Should().Contain("/Account/AccessDenied");
        (await NovaTechWebFactory.IniciarSesionAsync(_factory.CrearCliente(), email, ClaveNueva)).StatusCode.Should().Be(HttpStatusCode.OK);

        var admin = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);
        (await admin.GetAsync($"/Usuarios/RestablecerPassword/{usuario.Id}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await NovaTechWebFactory.EnviarFormularioAsync(admin, "/Usuarios/RestablecerPassword", campos)).StatusCode.Should().Be(HttpStatusCode.Redirect);
        (await NovaTechWebFactory.IniciarSesionAsync(_factory.CrearCliente(), email, ClaveNueva)).StatusCode.Should().Be(HttpStatusCode.Redirect);
    }
}
