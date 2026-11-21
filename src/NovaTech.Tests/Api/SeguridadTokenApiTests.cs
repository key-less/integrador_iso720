using System.Net;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using NovaTech.Tests.Integracion;

namespace NovaTech.Tests.Api;

/// <summary>
/// Autenticación y autorización de la API: sin token, token alterado, vencido o firmado con otra clave, usuario
/// desactivado después de emitir el token (revocación), rol sin permiso, cookie del MVC (no sirve en la API),
/// HTTP sin TLS y rutas inexistentes. Todas las respuestas deben ser ProblemDetails, nunca HTML ni redirecciones.
/// </summary>
public class SeguridadTokenApiTests : IClassFixture<NovaTechWebFactory>
{
    private readonly NovaTechWebFactory _factory;

    public SeguridadTokenApiTests(NovaTechWebFactory factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData("/api/productos")]
    [InlineData("/api/productos/1")]
    [InlineData("/api/clientes")]
    [InlineData("/api/clientes/1")]
    [InlineData("/api/facturas/1")]
    [InlineData("/api/facturas/1/pdf")]
    public async Task TC57_SinToken_401EnJsonSinRedireccionAlLogin(string ruta)
    {
        var respuesta = await _factory.CrearCliente().GetAsync(ruta);

        var problema = await respuesta.DebeSerProblemaAsync(HttpStatusCode.Unauthorized);
        respuesta.Headers.Location.Should().BeNull("la API nunca redirige al login de la cookie");
        respuesta.Headers.WwwAuthenticate.ToString().Should().StartWith("Bearer");
        problema["detail"]!.GetValue<string>().Should().Contain("POST /api/auth/token");
    }

    [Fact]
    public async Task TC57_PostVentaSinToken_401()
    {
        var respuesta = await _factory.CrearCliente().PostVentaAsync(ApiPrueba.Venta(Guid.NewGuid(), 1, "Efectivo", (1, 1, 0m)));

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TC57_TokenAlterado_401()
    {
        var token = await _factory.TokenAsync(NovaTechWebFactory.VendedorEmail);
        var partes = token.Split('.');
        // Se cambia la carga (por ejemplo, para hacerse pasar por otro usuario) sin poder recalcular la firma.
        var carga = Encoding.UTF8.GetString(Base64UrlEncoder.DecodeBytes(partes[1])).Replace("\"Vendedor\"", "\"Administrador\"");
        var alterado = $"{partes[0]}.{Base64UrlEncoder.Encode(carga)}.{partes[2]}";

        var respuesta = await _factory.ConToken(alterado).GetAsync("/api/productos");

        var problema = await respuesta.DebeSerProblemaAsync(HttpStatusCode.Unauthorized);
        problema["detail"]!.GetValue<string>().Should().Contain("no es válido");
        respuesta.Headers.WwwAuthenticate.ToString().Should().Contain("invalid_token");
    }

    [Fact]
    public async Task TC57_TokenVencido_401ConMensajeDeExpiracion()
    {
        var token = await _factory.TokenAsync(NovaTechWebFactory.VendedorEmail, DateTime.UtcNow.AddHours(-2));

        var respuesta = await _factory.ConToken(token).GetAsync("/api/productos");

        var problema = await respuesta.DebeSerProblemaAsync(HttpStatusCode.Unauthorized);
        problema["detail"]!.GetValue<string>().Should().Contain("expiró");
    }

    [Theory]
    [InlineData("otra-clave-de-firma-que-no-es-la-de-NovaTech-2026!!", "NovaTech", "NovaTech.Api")]
    [InlineData("pruebas-automatizadas-NovaTech-Api-clave-HS256-de-32-bytes-o-mas", "OtroEmisor", "NovaTech.Api")]
    [InlineData("pruebas-automatizadas-NovaTech-Api-clave-HS256-de-32-bytes-o-mas", "NovaTech", "OtraAudiencia")]
    public async Task TC57_TokenDeOtraClaveEmisorOAudiencia_401(string clave, string emisor, string audiencia)
    {
        var id = await _factory.IdUsuarioAsync(NovaTechWebFactory.AdminEmail);
        var falso = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = emisor,
            Audience = audiencia,
            Expires = DateTime.UtcNow.AddMinutes(10),
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(clave)), SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object> { ["sub"] = id.ToString(), ["role"] = "Administrador", ["name"] = "Intruso" }
        });

        var respuesta = await _factory.ConToken(falso).GetAsync("/api/productos");

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TC57_TokenSinFirma_AlgNone_401()
    {
        var id = await _factory.IdUsuarioAsync(NovaTechWebFactory.AdminEmail);
        var cabecera = Base64UrlEncoder.Encode("{\"alg\":\"none\",\"typ\":\"JWT\"}");
        var exp = DateTimeOffset.UtcNow.AddMinutes(10).ToUnixTimeSeconds();
        var carga = Base64UrlEncoder.Encode($"{{\"sub\":\"{id}\",\"role\":\"Administrador\",\"iss\":\"NovaTech\",\"aud\":\"NovaTech.Api\",\"exp\":{exp}}}");

        var respuesta = await _factory.ConToken($"{cabecera}.{carga}.").GetAsync("/api/productos");

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TC57_UsuarioDesactivadoDespuesDeEmitirElToken_401()
    {
        var usuario = await _factory.AgregarVendedorAsync("revocado.api@test.com");
        var cliente = await _factory.ClienteApiAsync("revocado.api@test.com");
        (await cliente.GetAsync("/api/productos")).StatusCode.Should().Be(HttpStatusCode.OK);

        await _factory.DesactivarUsuarioAsync(usuario.Id);
        var respuesta = await cliente.GetAsync("/api/productos");

        var problema = await respuesta.DebeSerProblemaAsync(HttpStatusCode.Unauthorized);
        problema["detail"]!.GetValue<string>().Should().Contain("inactivo");
    }

    [Fact]
    public async Task TC57_RolCambiadoDespuesDeEmitirElToken_SeUsaElRolVigente()
    {
        await _factory.UsuarioConRolAsync(ApiPrueba.RolAlmacen);
        var usuario = await _factory.AgregarVendedorAsync("cambio.rol.api@test.com");
        var cliente = await _factory.ClienteApiAsync("cambio.rol.api@test.com");
        (await cliente.GetAsync("/api/clientes")).StatusCode.Should().Be(HttpStatusCode.OK, "un vendedor puede ver clientes");

        await _factory.CambiarRolAsync(usuario.Id, ApiPrueba.RolAlmacen);

        // El token dice "Vendedor", pero la base de datos dice "Almacen": manda la base de datos.
        await (await cliente.GetAsync("/api/clientes")).DebeSerProblemaAsync(HttpStatusCode.Forbidden);
        (await cliente.GetAsync("/api/productos")).StatusCode.Should().Be(HttpStatusCode.OK, "Almacén sí puede ver productos");
    }

    [Theory]
    [InlineData(ApiPrueba.RolAlmacen)]
    [InlineData(ApiPrueba.RolFacturacion)]
    public async Task TC57_RolSinPermisoDeVenta_PostVentas403(string rol)
    {
        var email = await _factory.UsuarioConRolAsync(rol);
        var cliente = await _factory.ClienteApiAsync(email);

        var respuesta = await cliente.PostVentaAsync(ApiPrueba.Venta(Guid.NewGuid(), 1, "Efectivo", (1, 1, 0m)));

        var problema = await respuesta.DebeSerProblemaAsync(HttpStatusCode.Forbidden);
        problema["title"]!.GetValue<string>().Should().Be("Acceso denegado");
        respuesta.Headers.Location.Should().BeNull("la API no redirige a /Account/AccessDenied");
    }

    [Fact]
    public async Task TC57_Almacen_NoVeClientesNiFacturas403()
    {
        var cliente = await _factory.ClienteApiAsync(await _factory.UsuarioConRolAsync(ApiPrueba.RolAlmacen));

        await (await cliente.GetAsync("/api/clientes")).DebeSerProblemaAsync(HttpStatusCode.Forbidden);
        await (await cliente.GetAsync("/api/facturas/1")).DebeSerProblemaAsync(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task TC57_CookieDeSesionMvc_NoAutenticaEnLaApi()
    {
        // Protección contra CSRF: una cookie (que el navegador envía sola) no basta; la API solo acepta Bearer.
        var navegador = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);
        (await navegador.GetAsync("/Clientes")).StatusCode.Should().Be(HttpStatusCode.OK, "la cookie sí sirve en las pantallas");

        var respuesta = await navegador.GetAsync("/api/clientes");

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TC57_PorHttpSinTls_400SinRedirigir()
    {
        var cliente = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("http://localhost")
        });

        var respuesta = await cliente.GetAsync("/api/productos");

        var problema = await respuesta.DebeSerProblemaAsync(HttpStatusCode.BadRequest);
        problema["detail"]!.GetValue<string>().Should().Contain("HTTPS");
        respuesta.Headers.Location.Should().BeNull();
    }

    [Theory]
    [InlineData("/api/no-existe")]
    [InlineData("/api/productos/abc")]
    [InlineData("/api/facturas/1/xml")]
    public async Task TC57_RutaInexistente_404EnJson(string ruta)
    {
        var anonimo = await _factory.CrearCliente().GetAsync(ruta);
        var autenticado = await (await _factory.ClienteApiAsync(NovaTechWebFactory.AdminEmail)).GetAsync(ruta);

        await anonimo.DebeSerProblemaAsync(HttpStatusCode.NotFound);
        await autenticado.DebeSerProblemaAsync(HttpStatusCode.NotFound);
        anonimo.Headers.Location.Should().BeNull();
    }

    [Fact]
    public async Task TC57_PantallasMvc_SiguenRedirigiendoAlLogin()
    {
        // La API no debe cambiar el comportamiento de la cookie en el resto del sitio.
        var respuesta = await _factory.CrearCliente().GetAsync("/Clientes");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        respuesta.Headers.Location!.OriginalString.Should().Contain("/Account/Login");
    }
}
