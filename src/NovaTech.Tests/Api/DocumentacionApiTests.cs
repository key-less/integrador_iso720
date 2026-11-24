using System.Net;
using System.Text.Json.Nodes;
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
        await File.WriteAllTextAsync(destino, texto);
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
