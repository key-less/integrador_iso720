using System.Net;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using NovaTech.Tests.Integracion;
using NovaTech.Web.Api;

namespace NovaTech.Tests.Api;

/// <summary>
/// Documentación viva de la API: el documento OpenAPI se publica en Testing, incluye los endpoints y el esquema
/// Bearer, y se exporta a <c>docs/api/openapi.json</c>. También cubre el preflight CORS de la SPA.
/// </summary>
public class DocumentacionApiTests : IClassFixture<NovaTechWebFactory>
{
    private readonly NovaTechWebFactory _factory;

    public DocumentacionApiTests(NovaTechWebFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task TC61_SwaggerJson_DisponibleConEndpointsYSeguridadYSeExporta()
    {
        var cliente = _factory.CrearCliente();

        var respuesta = await cliente.GetAsync(DocumentacionApi.RutaDocumento);

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
        var texto = await respuesta.Content.ReadAsStringAsync();
        var documento = JsonNode.Parse(texto)!;
        documento["openapi"]!.GetValue<string>().Should().StartWith("3.");
        documento["info"]!["title"]!.GetValue<string>().Should().Be("NovaTech API");
        documento["paths"]!["/api/auth/token"]!["post"].Should().NotBeNull();
        documento["paths"]!["/api/ventas"]!["post"].Should().NotBeNull();
        documento["paths"]!["/api/facturas/{id}"]!["get"].Should().NotBeNull();
        documento["paths"]!["/api/facturas/{id}/pdf"]!["get"].Should().NotBeNull();
        documento["components"]!["securitySchemes"]!["Bearer"].Should().NotBeNull();

        var destino = Path.Combine(RaizRepo(), "docs", "api", "openapi.json");
        Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
        // Los comentarios XML traen los saltos de línea del sistema operativo: así el archivo sale igual en Windows y Linux.
        await File.WriteAllTextAsync(destino, texto.Replace("\\r\\n", "\\n"));
        File.Exists(destino).Should().BeTrue("el contrato exige exportar el openapi.json a docs/api");
    }

    [Fact]
    public async Task TC61_CorsPreflightOrigenPermitido_DevuelveCabecerasDeLaSpa()
    {
        var cliente = _factory.CrearCliente();
        var solicitud = new HttpRequestMessage(HttpMethod.Options, "/api/productos");
        solicitud.Headers.Add("Origin", ConfiguracionApi.OrigenSpaPorDefecto);
        solicitud.Headers.Add("Access-Control-Request-Method", "GET");
        solicitud.Headers.Add("Access-Control-Request-Headers", "Authorization, Content-Type");

        var respuesta = await cliente.SendAsync(solicitud);

        respuesta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        respuesta.Headers.GetValues("Access-Control-Allow-Origin").Should().ContainSingle()
            .Which.Should().Be(ConfiguracionApi.OrigenSpaPorDefecto);
        string.Join(",", respuesta.Headers.GetValues("Access-Control-Allow-Methods")).Should().Contain("GET");
        string.Join(",", respuesta.Headers.GetValues("Access-Control-Allow-Headers")).Should().Contain("Authorization");
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    public async Task TC204_CorsPreflightMetodoNoSoportado_NoRedirigeAlLogin(string metodo)
    {
        var cliente = _factory.CrearCliente();
        var solicitud = new HttpRequestMessage(HttpMethod.Options, "/api/productos");
        solicitud.Headers.Add("Origin", ConfiguracionApi.OrigenSpaPorDefecto);
        solicitud.Headers.Add("Access-Control-Request-Method", metodo);

        var respuesta = await cliente.SendAsync(solicitud);

        respuesta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        respuesta.Headers.Location.Should().BeNull("un preflight de /api nunca debe redirigir al login de la cookie");
        var metodosPermitidos = respuesta.Headers.TryGetValues("Access-Control-Allow-Methods", out var valores)
            ? string.Join(",", valores)
            : string.Empty;
        metodosPermitidos.Should().Contain(metodo == "POST" ? "POST" : "GET",
            "la política solo anuncia los métodos configurados; un origen permitido por sí solo no autoriza PUT");
        if (metodo == "PUT") metodosPermitidos.Should().NotContain("PUT");
    }

    [Fact]
    public async Task TC208_CorsPreflightRutaBaseApi_DevuelveRespuestaSinRedireccion()
    {
        var cliente = _factory.CrearCliente();
        var solicitud = new HttpRequestMessage(HttpMethod.Options, "/api");
        solicitud.Headers.Add("Origin", ConfiguracionApi.OrigenSpaPorDefecto);
        solicitud.Headers.Add("Access-Control-Request-Method", "GET");

        var respuesta = await cliente.SendAsync(solicitud);

        respuesta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        respuesta.Headers.Location.Should().BeNull();
        respuesta.Headers.GetValues("Access-Control-Allow-Origin").Should().ContainSingle()
            .Which.Should().Be(ConfiguracionApi.OrigenSpaPorDefecto);
    }

    [Fact]
    public async Task TC209_MetodoNoPermitidoEnApi_DevuelveProblemDetails()
    {
        var cliente = _factory.CrearCliente();

        var respuesta = await cliente.PutAsync("/api/productos", new StringContent("{}", System.Text.Encoding.UTF8, "application/json"));

        respuesta.StatusCode.Should().Be(HttpStatusCode.MethodNotAllowed);
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be(ProblemasApi.TipoContenido);
        var problema = JsonNode.Parse(await respuesta.Content.ReadAsStringAsync())!;
        problema["title"]!.GetValue<string>().Should().Be(ProblemasApi.TituloPara(StatusCodes.Status405MethodNotAllowed));
    }

    [Fact]
    public async Task TC210_TipoContenidoNoSoportadoEnApi_DevuelveProblemDetails()
    {
        var cliente = _factory.CrearCliente();
        var solicitud = new HttpRequestMessage(HttpMethod.Post, "/api/auth/token")
        {
            Content = new StringContent("{}", System.Text.Encoding.UTF8, "text/plain")
        };

        var respuesta = await cliente.SendAsync(solicitud);

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnsupportedMediaType);
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be(ProblemasApi.TipoContenido);
        var problema = JsonNode.Parse(await respuesta.Content.ReadAsStringAsync())!;
        problema["title"]!.GetValue<string>().Should().Be(ProblemasApi.TituloPara(StatusCodes.Status415UnsupportedMediaType));
    }

    [Fact]
    public async Task TC61_CorsPreflightOrigenAjeno_NoConcedePermiso()
    {
        var cliente = _factory.CrearCliente();
        var solicitud = new HttpRequestMessage(HttpMethod.Options, "/api/productos");
        solicitud.Headers.Add("Origin", "https://sitio-ajeno.example");
        solicitud.Headers.Add("Access-Control-Request-Method", "GET");

        var respuesta = await cliente.SendAsync(solicitud);

        respuesta.Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();
    }

    private static string RaizRepo()
    {
        var directorio = new DirectoryInfo(AppContext.BaseDirectory);
        while (directorio is not null && !File.Exists(Path.Combine(directorio.FullName, "NovaTech.sln")))
        {
            directorio = directorio.Parent;
        }

        return directorio?.FullName
            ?? throw new InvalidOperationException("No se encontró la raíz del repositorio (NovaTech.sln) desde " + AppContext.BaseDirectory);
    }
}
