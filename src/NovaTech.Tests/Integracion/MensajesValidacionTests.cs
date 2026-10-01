using System.Net;
using System.Text.RegularExpressions;

namespace NovaTech.Tests.Integracion;

public partial class MensajesValidacionTests : IClassFixture<NovaTechWebFactory>
{
    private readonly NovaTechWebFactory _factory;

    public MensajesValidacionTests(NovaTechWebFactory factory)
    {
        _factory = factory;
    }

    private static string Html(string contenido) => WebUtility.HtmlDecode(contenido);

    [GeneratedRegex("data-val-[a-z]+=\"(The |[^\"]* must )[^\"]*\"")]
    private static partial Regex MensajeValidacionEnIngles();

    [Theory]
    [InlineData("/Clientes/Create")]
    [InlineData("/Clientes")]
    [InlineData("/Productos/Create")]
    [InlineData("/Productos")]
    [InlineData("/Categorias/Create")]
    [InlineData("/Usuarios/Create")]
    public async Task Formularios_NoExponenMensajesDeValidacionEnIngles(string ruta)
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);

        var html = Html(await cliente.GetStringAsync(ruta));

        MensajeValidacionEnIngles().Matches(html).Select(m => m.Value).Should().BeEmpty();
    }

    [Fact]
    public async Task Login_NoExponeMensajesDeValidacionEnIngles()
    {
        var html = Html(await _factory.CrearCliente().GetStringAsync("/Account/Login"));

        MensajeValidacionEnIngles().Matches(html).Select(m => m.Value).Should().BeEmpty();
    }

    [Fact]
    public async Task ClientesCreate_CamposNumericosRequeridos_UsanMensajesEnEspanol()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);

        var html = Html(await cliente.GetStringAsync("/Clientes/Create"));

        html.Should().Contain("data-val-required=\"El campo Límite de Crédito es obligatorio.\"");
        html.Should().Contain("data-val-number=\"El campo Límite de Crédito debe ser un número.\"");
    }

    [Fact]
    public async Task ProductosCreate_ValorNoNumerico_MuestraErrorEnEspanol()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);

        var respuesta = await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Productos/Create", new Dictionary<string, string>
        {
            ["CategoriaId"] = "1",
            ["CodigoSKU"] = "SKU-MSG-01",
            ["Nombre"] = "Producto",
            ["PrecioUnitario"] = "abc",
            ["CostoUnitario"] = "10",
            ["StockMinimo"] = ""
        });

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = Html(await respuesta.Content.ReadAsStringAsync());
        html.Should().Contain("El valor 'abc' no es válido para Precio Unitario.");
        html.Should().Contain("data-val-required=\"El campo Stock Mínimo es obligatorio.\"");
        html.Should().Contain(">Este campo es obligatorio.</span>");
        html.Should().NotContain("is not valid").And.NotContain("is invalid").And.NotContain("field is required");
    }
}
