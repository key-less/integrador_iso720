using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using NovaTech.Tests.Integracion;

namespace NovaTech.Tests.Api;

/// <summary>
/// Login único: la SPA no tiene formulario propio. La Web (sesión por cookie) emite un código de un solo uso,
/// atado a un desafío PKCE, y la SPA lo canjea en <c>POST /api/auth/intercambio</c> por su JWT.
/// </summary>
public class InicioSesionUnicoTests : IClassFixture<NovaTechWebFactory>
{
    private const string Estado = "estado-de-prueba-0123456789";
    private readonly NovaTechWebFactory _factory;

    public InicioSesionUnicoTests(NovaTechWebFactory factory)
    {
        _factory = factory;
    }

    private static (string Verificador, string Desafio) Pkce()
    {
        var verificador = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var desafio = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verificador)));
        return (verificador, desafio);
    }

    private static string RutaAutorizar(string desafio) => $"/Account/AutorizarSpa?state={Estado}&desafio={desafio}";

    private async Task<string> CodigoAsync(string email, string desafio)
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(email);
        var respuesta = await cliente.GetAsync(RutaAutorizar(desafio));
        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        var fragmento = QueryHelpers.ParseQuery(new Uri(cliente.BaseAddress!, respuesta.Headers.Location!).Fragment.TrimStart('#'));
        return fragmento["codigo"].ToString();
    }

    private Task<HttpResponseMessage> CanjearAsync(string codigo, string verificador) =>
        _factory.CrearCliente().PostAsJsonAsync("/api/auth/intercambio", new { codigo, verificador });

    [Fact]
    public async Task TC228_AutorizarSpa_SinSesion_LlevaAlLoginYRegresaAlAutorizar()
    {
        var respuesta = await _factory.CrearCliente().GetAsync(RutaAutorizar(Pkce().Desafio));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        var destino = respuesta.Headers.Location!.ToString();
        destino.Should().StartWith("https://localhost/Account/Login");
        Uri.UnescapeDataString(destino).Should().Contain("/Account/AutorizarSpa?state=" + Estado);
    }

    [Fact]
    public async Task TC229_AutorizarSpa_ConSesion_RedirigeALaSpaConCodigoYEstadoEnElFragmento()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);

        var respuesta = await cliente.GetAsync(RutaAutorizar(Pkce().Desafio));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        respuesta.Headers.CacheControl!.NoStore.Should().BeTrue();
        var destino = new Uri(cliente.BaseAddress!, respuesta.Headers.Location!);
        destino.GetLeftPart(UriPartial.Path).Should().Be("https://localhost/punto-de-venta/sso");
        destino.Query.Should().BeEmpty("el código no debe viajar al servidor de la SPA ni quedar en sus registros");
        var fragmento = QueryHelpers.ParseQuery(destino.Fragment.TrimStart('#'));
        fragmento["state"].ToString().Should().Be(Estado);
        fragmento["codigo"].ToString().Should().HaveLength(43);
    }

    [Theory]
    [InlineData("state=corto&desafio=abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQ")]
    [InlineData("state=estado-de-prueba-0123456789&desafio=no-es-un-sha256")]
    [InlineData("desafio=abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQ")]
    public async Task TC230_AutorizarSpa_ParametrosInvalidos_400(string consulta)
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);

        var respuesta = await cliente.GetAsync("/Account/AutorizarSpa?" + consulta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task TC231_Intercambio_CodigoYVerificadorValidos_DevuelveJwtDelUsuarioYLuegoSeRechaza()
    {
        var (verificador, desafio) = Pkce();
        var codigo = await CodigoAsync(NovaTechWebFactory.VendedorEmail, desafio);

        var respuesta = await CanjearAsync(codigo, verificador);

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        respuesta.Headers.CacheControl!.NoStore.Should().BeTrue();
        var json = await respuesta.JsonAsync();
        json["usuario"]!["email"]!.GetValue<string>().Should().Be(NovaTechWebFactory.VendedorEmail);
        var token = json["accessToken"]!.GetValue<string>();
        (await _factory.ConToken(token).GetAsync("/api/productos")).StatusCode.Should().Be(HttpStatusCode.OK);

        var repetido = await CanjearAsync(codigo, verificador);
        await repetido.DebeSerProblemaAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TC232_Intercambio_VerificadorDeOtroDesafio_401()
    {
        var codigo = await CodigoAsync(NovaTechWebFactory.VendedorEmail, Pkce().Desafio);

        var respuesta = await CanjearAsync(codigo, Pkce().Verificador);

        var problema = await respuesta.DebeSerProblemaAsync(HttpStatusCode.Unauthorized);
        problema["detail"]!.GetValue<string>().Should().Contain("no es válido");
    }

    [Fact]
    public async Task TC233_Intercambio_UsuarioDesactivadoTrasEmitirElCodigo_401()
    {
        var email = "sso.desactivado@test.com";
        var usuario = await _factory.AgregarVendedorAsync(email);
        var (verificador, desafio) = Pkce();
        var codigo = await CodigoAsync(email, desafio);
        await _factory.DesactivarUsuarioAsync(usuario.Id);

        var respuesta = await CanjearAsync(codigo, verificador);

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("", "form-action 'self';", "/punto-de-venta/sso")]
    [InlineData("https://localhost:5173/", "form-action 'self' https://localhost:5173;", "https://localhost:5173/sso")]
    public async Task TC235_ConfiguracionSpa_AlineaCspYDestinoDelCodigo(string urlSpa, string directiva, string callback)
    {
        using var servidor = _factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["Spa:Url"] = urlSpa })));
        using var cliente = servidor.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        var respuesta = await cliente.GetAsync("/Account/Login");
        var csp = respuesta.Headers.GetValues("Content-Security-Policy").Single();
        csp.Should().Contain(directiva).And.Contain("default-src 'self';");

        await NovaTechWebFactory.IniciarSesionAsync(cliente, NovaTechWebFactory.VendedorEmail, NovaTechWebFactory.Password);
        var destino = await cliente.GetAsync(RutaAutorizar(Pkce().Desafio));
        destino.StatusCode.Should().Be(HttpStatusCode.Redirect);
        destino.Headers.Location!.OriginalString.Should().StartWith(callback + "#");
    }

    [Fact]
    public async Task TC234_Intercambio_SinDatos_400()
    {
        var respuesta = await _factory.CrearCliente().PostAsJsonAsync("/api/auth/intercambio", new { codigo = "" });

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.BadRequest);
    }
}
