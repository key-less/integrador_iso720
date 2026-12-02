using System.Net;
using NovaTech.Domain.Constants;

namespace NovaTech.Tests.Integracion;

public class AutenticacionTests : IClassFixture<NovaTechWebFactory>
{
    private const string MensajeGenerico = "Email o contraseña incorrectos.";
    private readonly NovaTechWebFactory _factory;

    public AutenticacionTests(NovaTechWebFactory factory)
    {
        _factory = factory;
    }

    private static string Ruta(HttpResponseMessage respuesta) => respuesta.Headers.Location!.OriginalString;

    [Theory]
    [InlineData("/")]
    [InlineData("/Clientes")]
    [InlineData("/Productos")]
    [InlineData("/Categorias")]
    [InlineData("/Usuarios")]
    public async Task SinAutenticar_RedirigeALoginConReturnUrl(string ruta)
    {
        var cliente = _factory.CrearCliente();

        var respuesta = await cliente.GetAsync(ruta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        Ruta(respuesta).Should().StartWith("https://localhost/Account/Login?ReturnUrl=");
        Uri.UnescapeDataString(Ruta(respuesta)).Should().EndWith($"ReturnUrl={ruta}");
    }

    [Fact]
    public async Task Login_Get_EsAnonimoYTieneFormularioConAntiforgery()
    {
        var cliente = _factory.CrearCliente();

        var respuesta = await cliente.GetAsync("/Account/Login");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var token = await NovaTechWebFactory.ObtenerTokenAntiforgeryAsync(cliente, "/Account/Login");
        token.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Error_EsAnonimo()
    {
        var cliente = _factory.CrearCliente();

        var respuesta = await cliente.GetAsync("/Home/Error");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Login_CredencialesValidas_RedirigeAInicioConCookieSegura()
    {
        var cliente = _factory.CrearCliente();

        var respuesta = await NovaTechWebFactory.IniciarSesionAsync(cliente, NovaTechWebFactory.VendedorEmail, NovaTechWebFactory.Password);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        Ruta(respuesta).Should().Be("/");
        var cookie = respuesta.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("NovaTech.Auth="));
        cookie.Should().ContainEquivalentOf("httponly");
        cookie.Should().ContainEquivalentOf("secure");
        cookie.Should().ContainEquivalentOf("samesite=strict");
    }

    [Fact]
    public async Task Login_Valido_LayoutMuestraUsuarioYCerrarSesion()
    {
        var cliente = _factory.CrearCliente();
        await NovaTechWebFactory.IniciarSesionAsync(cliente, NovaTechWebFactory.VendedorEmail, NovaTechWebFactory.Password);

        var html = await cliente.GetStringAsync("/");

        html.Should().Contain(NovaTechWebFactory.NombreVendedor);
        html.Should().Contain("action=\"/Account/Logout\"");
    }

    [Theory]
    [InlineData(NovaTechWebFactory.VendedorEmail, "Incorrecta2026*")]
    [InlineData("noexiste@test.com", NovaTechWebFactory.Password)]
    [InlineData(NovaTechWebFactory.InactivoEmail, NovaTechWebFactory.Password)]
    public async Task Login_Fallido_MuestraMensajeGenericoSinCookie(string email, string password)
    {
        var cliente = _factory.CrearCliente();

        var respuesta = await NovaTechWebFactory.IniciarSesionAsync(cliente, email, password);

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync()).Should().Contain(MensajeGenerico);
        respuesta.Headers.TryGetValues("Set-Cookie", out var cookies);
        (cookies ?? []).Should().NotContain(c => c.StartsWith("NovaTech.Auth="));
    }

    [Fact]
    public async Task Login_SinTokenAntiforgery_RetornaBadRequest()
    {
        var cliente = _factory.CrearCliente();
        var campos = new Dictionary<string, string>
        {
            ["Email"] = NovaTechWebFactory.VendedorEmail,
            ["Password"] = NovaTechWebFactory.Password
        };

        var respuesta = await cliente.PostAsync("/Account/Login", new FormUrlEncodedContent(campos));

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Login_ReturnUrlLocal_RedirigeAEsaRuta()
    {
        var cliente = _factory.CrearCliente();

        var respuesta = await NovaTechWebFactory.IniciarSesionAsync(cliente, NovaTechWebFactory.VendedorEmail, NovaTechWebFactory.Password, "/Clientes");

        Ruta(respuesta).Should().Be("/Clientes");
    }

    [Theory]
    [InlineData("https://evil.example.com/")]
    [InlineData("//evil.example.com/")]
    public async Task Login_ReturnUrlExterno_RedirigeAInicio(string returnUrl)
    {
        var cliente = _factory.CrearCliente();

        var respuesta = await NovaTechWebFactory.IniciarSesionAsync(cliente, NovaTechWebFactory.VendedorEmail, NovaTechWebFactory.Password, returnUrl);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        Ruta(respuesta).Should().Be("/");
    }

    [Fact]
    public async Task Usuarios_ConRolNoAdministrador_RedirigeAAccesoDenegado()
    {
        var cliente = _factory.CrearCliente();
        await NovaTechWebFactory.IniciarSesionAsync(cliente, NovaTechWebFactory.VendedorEmail, NovaTechWebFactory.Password);

        var respuesta = await cliente.GetAsync("/Usuarios");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        Ruta(respuesta).Should().StartWith("https://localhost/Account/AccessDenied");
        (await cliente.GetAsync(Ruta(respuesta))).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Usuarios_ConRolAdministrador_RetornaOk()
    {
        var cliente = _factory.CrearCliente();
        await NovaTechWebFactory.IniciarSesionAsync(cliente, NovaTechWebFactory.AdminEmail, NovaTechWebFactory.Password);

        var respuesta = await cliente.GetAsync("/Usuarios");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Logout_SinTokenAntiforgery_RetornaBadRequest()
    {
        var cliente = _factory.CrearCliente();
        await NovaTechWebFactory.IniciarSesionAsync(cliente, NovaTechWebFactory.VendedorEmail, NovaTechWebFactory.Password);

        var respuesta = await cliente.PostAsync("/Account/Logout", new FormUrlEncodedContent([]));

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Logout_ConToken_CierraSesion()
    {
        var cliente = _factory.CrearCliente();
        await NovaTechWebFactory.IniciarSesionAsync(cliente, NovaTechWebFactory.VendedorEmail, NovaTechWebFactory.Password);
        var token = await NovaTechWebFactory.ObtenerTokenAntiforgeryAsync(cliente, "/");

        var respuesta = await cliente.PostAsync("/Account/Logout", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token
        }));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        Ruta(respuesta).Should().Be("/Account/Login");
        var despues = await cliente.GetAsync("/");
        Ruta(despues).Should().StartWith("https://localhost/Account/Login");
    }

    [Fact]
    public async Task SesionActiva_UsuarioDesactivadoDespues_EsRechazada()
    {
        var usuario = await _factory.AgregarVendedorAsync("temporal@test.com");
        var cliente = _factory.CrearCliente();
        await NovaTechWebFactory.IniciarSesionAsync(cliente, usuario.Email, NovaTechWebFactory.Password);
        (await cliente.GetAsync("/")).StatusCode.Should().Be(HttpStatusCode.OK);

        await _factory.DesactivarUsuarioAsync(usuario.Id);
        var respuesta = await cliente.GetAsync("/");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        Ruta(respuesta).Should().StartWith("https://localhost/Account/Login");
    }

    [Fact]
    public async Task SesionActiva_RolCambiadoDespues_EsRechazada()
    {
        var usuario = await _factory.AgregarVendedorAsync("cambio.rol@test.com");
        var cliente = _factory.CrearCliente();
        await NovaTechWebFactory.IniciarSesionAsync(cliente, usuario.Email, NovaTechWebFactory.Password);
        (await cliente.GetAsync("/")).StatusCode.Should().Be(HttpStatusCode.OK);

        await _factory.CambiarRolAsync(usuario.Id, RolesSistema.Administrador);
        var respuesta = await cliente.GetAsync("/");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        Ruta(respuesta).Should().StartWith("https://localhost/Account/Login");
    }

    [Fact]
    public async Task SesionActiva_RolDesactivadoDespues_EsRechazada()
    {
        const string email = "rol.temporal@test.com";
        var rolId = await _factory.AgregarRolConUsuarioAsync("Auditor", email);
        var cliente = _factory.CrearCliente();
        await NovaTechWebFactory.IniciarSesionAsync(cliente, email, NovaTechWebFactory.Password);
        (await cliente.GetAsync("/")).StatusCode.Should().Be(HttpStatusCode.OK);

        await _factory.DesactivarRolAsync(rolId);
        var respuesta = await cliente.GetAsync("/");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        Ruta(respuesta).Should().StartWith("https://localhost/Account/Login");
    }

    [Fact]
    public async Task Error_SinAutenticar_NoMuestraMenuDeLaAplicacion()
    {
        var cliente = _factory.CrearCliente();

        var html = await cliente.GetStringAsync("/Home/Error");

        html.Should().NotContain("cabecera-app");
        html.Should().NotContain("href=\"/Clientes\"");
        html.Should().Contain("Ha ocurrido un error");
    }

    [Fact]
    public async Task Error_Autenticado_MuestraLayoutDeLaAplicacion()
    {
        var cliente = _factory.CrearCliente();
        await NovaTechWebFactory.IniciarSesionAsync(cliente, NovaTechWebFactory.VendedorEmail, NovaTechWebFactory.Password);

        var html = await cliente.GetStringAsync("/Home/Error");

        html.Should().Contain("id=\"cabecera-app\"");
    }
}
