using FluentAssertions;
using NovaTech.Domain.Constants;

namespace NovaTech.Tests.Integracion;

public class LayoutTests : IClassFixture<NovaTechWebFactory>
{
    private const string EnlacePuntoDeVenta = "href=\"/punto-de-venta/entrar\"";
    private readonly NovaTechWebFactory _factory;

    public LayoutTests(NovaTechWebFactory factory) => _factory = factory;

    [Fact]
    public async Task TC237_Inicio_Vendedor_MuestraCabeceraConMarcaYEnlaceAlPuntoDeVenta()
    {
        var cliente = _factory.CrearCliente();
        await NovaTechWebFactory.IniciarSesionAsync(cliente, NovaTechWebFactory.VendedorEmail, NovaTechWebFactory.Password);

        var html = await cliente.GetStringAsync("/");

        html.Should().Contain("id=\"cabecera-app\"");
        html.Should().Contain("class=\"marca__nombre\">NovaTech<");
        html.Should().Contain(EnlacePuntoDeVenta);
        html.Should().Contain("Punto de venta");
    }

    [Fact]
    public async Task TC237_Inicio_RolSinPermisoDeVenta_NoMuestraEnlaceAlPuntoDeVenta()
    {
        await _factory.AgregarRolConUsuarioAsync(RolesSistema.Almacen, "almacen.layout@test.com");
        var cliente = _factory.CrearCliente();
        await NovaTechWebFactory.IniciarSesionAsync(cliente, "almacen.layout@test.com", NovaTechWebFactory.Password);

        var html = await cliente.GetStringAsync("/");

        html.Should().Contain("id=\"cabecera-app\"");
        html.Should().NotContain(EnlacePuntoDeVenta);
    }

    [Fact]
    public async Task PuntoDeVentaIntegrado_SirveRutasDirectasYRecursosSinSesion()
    {
        using var cliente = _factory.CrearCliente();
        var html = await cliente.GetStringAsync("/punto-de-venta/entrar");
        html.Should().Contain("<title>NovaTech · Ventas</title>").And.Contain("/punto-de-venta/assets/");

        (await cliente.GetAsync("/punto-de-venta/catalogo")).StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        (await cliente.GetAsync("/punto-de-venta/favicon.svg")).StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        (await cliente.GetAsync("/punto-de-venta/assets/ausente.js")).StatusCode.Should().Be(System.Net.HttpStatusCode.NotFound);
        (await cliente.GetAsync("/punto-de-venta/appsettings.json")).StatusCode.Should().Be(System.Net.HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task TC238_Logout_PorGet_PideConfirmacionConFormularioProtegido()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);

        var respuesta = await cliente.GetAsync("/Account/Logout");

        respuesta.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var html = await respuesta.Content.ReadAsStringAsync();
        html.Should().Contain("action=\"/Account/Logout\"");
        html.Should().Contain("__RequestVerificationToken");
        (await cliente.GetAsync("/")).StatusCode.Should().Be(System.Net.HttpStatusCode.OK, "un GET no cierra la sesión");
    }

    [Fact]
    public async Task TC238_Logout_PorGetSinSesion_VaAlLogin()
    {
        var respuesta = await _factory.CrearCliente().GetAsync("/Account/Logout");

        respuesta.StatusCode.Should().Be(System.Net.HttpStatusCode.Redirect);
        respuesta.Headers.Location!.ToString().Should().Contain("/Account/Login");
    }

    [Fact]
    public async Task TC237_Login_MuestraPanelDeMarcaYFormulario()
    {
        var cliente = _factory.CrearCliente();

        var html = await cliente.GetStringAsync("/Account/Login");

        html.Should().Contain("class=\"login__marca\"");
        html.Should().Contain("class=\"marca__nombre\">NovaTech<");
        html.Should().Contain("name=\"Password\"");
    }
}
