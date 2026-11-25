using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using NovaTech.Tests.Integracion;

namespace NovaTech.Tests.Api;

/// <summary>
/// <c>POST /api/auth/token</c> por HTTP. Esta clase hace a propósito menos de 5 solicitudes de token (el límite por minuto);
/// el 429 se prueba en <see cref="LimiteSolicitudesTokenTests"/>, con su propia fábrica.
/// </summary>
public class AutenticacionApiTests : IClassFixture<NovaTechWebFactory>
{
    private readonly NovaTechWebFactory _factory;

    public AutenticacionApiTests(NovaTechWebFactory factory)
    {
        _factory = factory;
    }

    private Task<HttpResponseMessage> PedirTokenAsync(object cuerpo) => _factory.CrearCliente().PostAsJsonAsync("/api/auth/token", cuerpo);

    [Fact]
    public async Task TC55_Token_CredencialesValidas_DevuelveJwtConClaimsYPermisos()
    {
        var respuesta = await PedirTokenAsync(new { email = NovaTechWebFactory.AdminEmail, password = NovaTechWebFactory.Password });

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        respuesta.Headers.CacheControl!.NoStore.Should().BeTrue("un token es una credencial");
        var json = await respuesta.JsonAsync();
        json["tokenType"]!.GetValue<string>().Should().Be("Bearer");
        json["expiraEn"]!.GetValue<int>().Should().Be(30 * 60);
        json["usuario"]!["email"]!.GetValue<string>().Should().Be(NovaTechWebFactory.AdminEmail);
        json["usuario"]!["rol"]!.GetValue<string>().Should().Be("Administrador");
        json["usuario"]!["permisos"]!.AsArray().Select(p => p!.GetValue<string>()).Should().Contain(["Ventas.Crear", "Facturacion.Emitir"]);

        var token = json["accessToken"]!.GetValue<string>();
        var carga = Carga(token);
        carga["iss"]!.GetValue<string>().Should().Be("NovaTech");
        carga["aud"]!.GetValue<string>().Should().Be("NovaTech.Api");
        carga["sub"]!.GetValue<string>().Should().Be((await _factory.IdUsuarioAsync(NovaTechWebFactory.AdminEmail)).ToString());
        carga["name"]!.GetValue<string>().Should().Be("Admin Prueba");
        carga["email"]!.GetValue<string>().Should().Be(NovaTechWebFactory.AdminEmail);
        carga["role"]!.GetValue<string>().Should().Be("Administrador");
        carga["jti"]!.GetValue<string>().Should().NotBeNullOrEmpty();
        (carga["exp"]!.GetValue<long>() - carga["iat"]!.GetValue<long>()).Should().Be(30 * 60);
        Cabecera(token)["alg"]!.GetValue<string>().Should().Be("HS256");

        // El token recién emitido sirve para llamar a la API.
        var cliente = _factory.ConToken(token);
        (await cliente.GetAsync("/api/productos")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task TC55_Token_ClaveIncorrecta_401ProblemDetailsSinRevelarLaCausa()
    {
        var respuesta = await PedirTokenAsync(new { email = NovaTechWebFactory.SupervisorEmail, password = "NoEsLaClave2026*" });

        var problema = await respuesta.DebeSerProblemaAsync(HttpStatusCode.Unauthorized);
        problema["detail"]!.GetValue<string>().Should().Be("Email o contraseña incorrectos.");
        problema["title"]!.GetValue<string>().Should().Be("No autenticado");
    }

    [Fact]
    public async Task TC55_Token_UsuarioInactivo_401()
    {
        var respuesta = await PedirTokenAsync(new { email = NovaTechWebFactory.InactivoEmail, password = NovaTechWebFactory.Password });

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TC55_Token_SinDatos_400ValidationProblemDetailsEnEspanol()
    {
        var respuesta = await PedirTokenAsync(new { email = "no-es-un-email" });

        var problema = await respuesta.DebeSerProblemaAsync(HttpStatusCode.BadRequest);
        problema["title"]!.GetValue<string>().Should().Be("La solicitud tiene errores de validación");
        var errores = problema["errors"]!.AsObject();
        errores["Email"]![0]!.GetValue<string>().Should().Be("El email no tiene un formato válido.");
        errores["Password"]![0]!.GetValue<string>().Should().Be("La contraseña es obligatoria.");
    }

    private static JsonNode Carga(string jwt) => Decodificar(jwt.Split('.')[1]);

    private static JsonNode Cabecera(string jwt) => Decodificar(jwt.Split('.')[0]);

    private static JsonNode Decodificar(string base64Url)
    {
        var base64 = base64Url.Replace('-', '+').Replace('_', '/');
        base64 = base64.PadRight(base64.Length + ((4 - (base64.Length % 4)) % 4), '=');
        return JsonNode.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(base64)))!;
    }
}

/// <summary>El login de la API admite 5 solicitudes por minuto por IP; la sexta responde 429 en ProblemDetails.</summary>
public class LimiteSolicitudesTokenTests : IClassFixture<NovaTechWebFactory>
{
    private readonly NovaTechWebFactory _factory;

    public LimiteSolicitudesTokenTests(NovaTechWebFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task TC56_Token_SextaSolicitudEnUnMinuto_429ConRetryAfter()
    {
        var cliente = _factory.CrearCliente();
        var cuerpo = new { email = NovaTechWebFactory.VendedorEmail, password = NovaTechWebFactory.Password };

        for (var i = 1; i <= 5; i++)
        {
            (await cliente.PostAsJsonAsync("/api/auth/token", cuerpo)).StatusCode.Should().Be(HttpStatusCode.OK, $"la solicitud {i} está dentro del límite");
        }

        var sexta = await cliente.PostAsJsonAsync("/api/auth/token", cuerpo);

        var problema = await sexta.DebeSerProblemaAsync(HttpStatusCode.TooManyRequests);
        problema["detail"]!.GetValue<string>().Should().Contain("5 solicitudes de token por minuto");
        sexta.Headers.RetryAfter.Should().NotBeNull();

        // El límite es solo del login: el resto de la API sigue respondiendo.
        var api = await _factory.ClienteApiAsync(NovaTechWebFactory.VendedorEmail);
        (await api.GetAsync("/api/productos")).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
