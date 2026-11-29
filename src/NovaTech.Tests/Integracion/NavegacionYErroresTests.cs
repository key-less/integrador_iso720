using System.Net;
using System.Text.RegularExpressions;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;

namespace NovaTech.Tests.Integracion;

public partial class NavegacionYErroresTests : IClassFixture<NovaTechWebFactory>
{
    private const string TextoNoEncontrado = "Recurso no encontrado";
    private readonly NovaTechWebFactory _factory;

    public NavegacionYErroresTests(NovaTechWebFactory factory)
    {
        _factory = factory;
    }

    private static string Html(string contenido) => WebUtility.HtmlDecode(contenido);

    [Theory]
    [InlineData("/Productos/Edit/99999")]
    [InlineData("/Productos/Details/99999")]
    [InlineData("/Clientes/Edit/99999")]
    [InlineData("/Clientes/Details/99999")]
    [InlineData("/Categorias/Edit/99999")]
    [InlineData("/Categorias/Details/99999")]
    [InlineData("/RutaQueNoExiste")]
    [InlineData("/Proximamente/modulo-inexistente")]
    public async Task TC11_RecursoInexistente_MuestraVistaAmigableCon404(string ruta)
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);

        var respuesta = await cliente.GetAsync(ruta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var html = Html(await respuesta.Content.ReadAsStringAsync());
        html.Should().Contain(TextoNoEncontrado);
        html.Should().Contain("NovaTech");
        html.Should().NotContainAny("Exception", "Stack", "InvalidOperation");
    }

    [Fact]
    public async Task TC11_UsuarioInexistenteComoAdministrador_MuestraVistaAmigableCon404()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);

        var respuesta = await cliente.GetAsync("/Usuarios/Details/99999");

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        Html(await respuesta.Content.ReadAsStringAsync()).Should().Contain(TextoNoEncontrado);
    }

    [Fact]
    public async Task ErrorNoEncontradoDirecto_Retorna404()
    {
        var cliente = _factory.CrearCliente();

        var respuesta = await cliente.GetAsync("/Home/Error/404");

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        Html(await respuesta.Content.ReadAsStringAsync()).Should().Contain(TextoNoEncontrado);
    }

    [Fact]
    public async Task TC213_HistorialCreditos_AbreElEstadoDeCuentaDelCliente()
    {
        var clienteId = await _factory.EnContextoAsync(async context =>
        {
            var registro = new Cliente
            {
                NombreCompleto = "Cliente historial",
                NumeroDocumento = "HIST-001",
                TipoDocumento = TipoDocumento.Pasaporte,
                Email = "historial@test.com",
                Telefono = "8095550101"
            };
            context.Clientes.Add(registro);
            await context.SaveChangesAsync();
            return registro.Id;
        });
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);

        var inicio = await cliente.GetStringAsync("/");
        Html(inicio).Should().Contain("Historial de créditos</a>").And.NotContain("/Proximamente/historial-creditos");
        var ficha = await cliente.GetStringAsync($"/Clientes/Details/{clienteId}");
        ficha.Should().Contain($"href=\"/Facturacion/EstadoCuenta/{clienteId}\"");
        Html(await cliente.GetStringAsync($"/Facturacion/EstadoCuenta/{clienteId}"))
            .Should().Contain("Cliente historial").And.Contain("Balance final");
    }

    [Fact]
    public async Task TC214_ParametrosSistema_MuestraConfiguracionVigenteSoloAlAdministrador()
    {
        var vendedor = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var admin = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);

        (await vendedor.GetStringAsync("/")).Should().NotContain("href=\"/ParametrosSistema\"");
        var denegado = await vendedor.GetAsync("/ParametrosSistema");
        (await admin.GetStringAsync("/")).Should().Contain("href=\"/ParametrosSistema\"");
        var permitido = await admin.GetAsync("/ParametrosSistema");

        denegado.StatusCode.Should().Be(HttpStatusCode.Redirect);
        denegado.Headers.Location!.OriginalString.Should().StartWith("https://localhost/Account/AccessDenied");
        permitido.StatusCode.Should().Be(HttpStatusCode.OK);
        Html(await permitido.Content.ReadAsStringAsync()).Should().Contain("ITBIS").And.Contain("Secuencias e-NCF");
    }

    [Theory]
    [InlineData("historial-creditos", "/Facturacion/EstadoCuenta")]
    [InlineData("parametros-sistema", "/ParametrosSistema")]
    public async Task TC215_Proximamente_ConservaElEnlaceAnterior(string modulo, string destino)
    {
        var admin = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);
        var redireccion = await admin.GetAsync($"/Proximamente/{modulo}");
        redireccion.StatusCode.Should().Be(HttpStatusCode.Redirect);
        redireccion.Headers.Location!.OriginalString.Should().Be(destino);
    }

    [Fact]
    public async Task Menu_ContieneOpcionesImplementadasDeLaEspecificacion()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);

        var html = await cliente.GetStringAsync("/");

        html.Should().Contain("href=\"/Clientes\"")
            .And.Contain("href=\"/Clientes/Create\"")
            .And.Contain("href=\"/Productos\"")
            .And.Contain("href=\"/Productos/Create\"")
            .And.Contain("href=\"/Categorias\"")
            .And.Contain("href=\"/Usuarios\"")
            .And.NotContain("/Staging/ComingSoon");
    }

    [Theory]
    [InlineData("/Proximamente/historial-creditos")]
    [InlineData("/Categorias/Details/1")]
    [InlineData("/Usuarios/Details/1")]
    [InlineData("/Clientes?Busqueda=x&Pagina=2")]
    public async Task SinAutenticar_RedirigeALogin(string ruta)
    {
        var cliente = _factory.CrearCliente();

        var respuesta = await cliente.GetAsync(ruta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        respuesta.Headers.Location!.OriginalString.Should().StartWith("https://localhost/Account/Login?ReturnUrl=");
    }

    [Theory]
    [InlineData("/Usuarios/Create")]
    [InlineData("/Usuarios/Details/1")]
    [InlineData("/Usuarios/Edit/1")]
    public async Task Usuarios_RolNoAdministrador_EsDenegado(string ruta)
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);

        var respuesta = await cliente.GetAsync(ruta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        respuesta.Headers.Location!.OriginalString.Should().StartWith("https://localhost/Account/AccessDenied");
    }

    [Fact]
    public async Task UsuariosToggleStatus_RolNoAdministradorConToken_EsDenegadoYNoCambiaNada()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var adminId = await _factory.EnContextoAsync(c => Task.FromResult(c.Usuarios.Single(u => u.Email == NovaTechWebFactory.AdminEmail).Id));

        var respuesta = await NovaTechWebFactory.EnviarFormularioAsync(cliente, $"/Usuarios/ToggleStatus/{adminId}", new Dictionary<string, string>());

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        respuesta.Headers.Location!.OriginalString.Should().StartWith("https://localhost/Account/AccessDenied");
        (await _factory.EnContextoAsync(c => Task.FromResult(c.Usuarios.Single(u => u.Id == adminId).IsActive))).Should().BeTrue();
    }

    [Theory]
    [InlineData("/Clientes/Create")]
    [InlineData("/Clientes/ToggleStatus/1")]
    [InlineData("/Productos/Create")]
    [InlineData("/Productos/ToggleStatus/1")]
    [InlineData("/Categorias/Create")]
    [InlineData("/Categorias/Edit/1")]
    [InlineData("/Categorias/ToggleStatus/1")]
    public async Task Post_SinTokenAntiforgery_EsRechazado(string ruta)
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);

        var respuesta = await cliente.PostAsync(ruta, new FormUrlEncodedContent(new Dictionary<string, string> { ["Id"] = "1", ["Nombre"] = "X" }));

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UsuariosCreate_AdministradorSinTokenAntiforgery_EsRechazado()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);

        var respuesta = await cliente.PostAsync("/Usuarios/Create", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["NombreCompleto"] = "Intruso",
            ["Email"] = "intruso@test.com",
            ["Password"] = NovaTechWebFactory.Password,
            ["ConfirmPassword"] = NovaTechWebFactory.Password,
            ["RolId"] = "1"
        }));

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await _factory.EnContextoAsync(c => Task.FromResult(c.Usuarios.Any(u => u.Email == "intruso@test.com")))).Should().BeFalse();
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/Account/Login")]
    [InlineData("/Clientes/Create")]
    public async Task RecursosCdn_TienenIntegridadSriYCrossOrigin(string ruta)
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);
        if (ruta == "/Account/Login") cliente = _factory.CrearCliente();

        var html = await cliente.GetStringAsync(ruta);

        var externos = RecursoExterno().Matches(html);
        externos.Should().NotBeEmpty();
        externos.Should().OnlyContain(m => m.Value.Contains("integrity=\"sha384-") && m.Value.Contains("crossorigin=\"anonymous\""));
    }

    [Fact]
    public async Task FormularioCliente_UsaNombresVisiblesYMarcaCamposObligatorios()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);

        var html = Html(await cliente.GetStringAsync("/Clientes/Create"));

        EtiquetaDe(html, "NumeroDocumento").Should().Contain("Número de Documento").And.Contain("campo-obligatorio");
        EtiquetaDe(html, "LimiteCredito").Should().Contain("Límite de Crédito");
        EtiquetaDe(html, "Direccion").Should().Contain("Dirección").And.NotContain("campo-obligatorio");
    }

    [Theory]
    [InlineData("/Productos/Create", "CodigoSKU", "Código SKU")]
    [InlineData("/Categorias/Create", "Nombre", "Nombre")]
    public async Task Formularios_MarcanCamposObligatorios(string ruta, string campo, string etiqueta)
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);

        var html = Html(await cliente.GetStringAsync(ruta));

        EtiquetaDe(html, campo).Should().Contain(etiqueta).And.Contain("campo-obligatorio");
    }

    [Fact]
    public async Task FormularioUsuario_UsaNombresVisiblesYMarcaCamposObligatorios()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);

        var html = Html(await cliente.GetStringAsync("/Usuarios/Create"));

        EtiquetaDe(html, "ConfirmPassword").Should().Contain("Confirmar Contraseña").And.Contain("campo-obligatorio");
        EtiquetaDe(html, "RolId").Should().Contain("Rol").And.Contain("campo-obligatorio");
        EtiquetaDe(html, "Telefono").Should().NotContain("campo-obligatorio");
    }

    private static string EtiquetaDe(string html, string campo)
    {
        var coincidencia = Regex.Match(html, $"<label[^>]*for=\"{campo}\"[^>]*>.*?</label>", RegexOptions.Singleline);
        coincidencia.Success.Should().BeTrue($"el formulario debe tener una etiqueta para {campo}");
        return coincidencia.Value;
    }

    [GeneratedRegex("<(?:script|link)[^>]+(?:src|href)=\"https://[^\"]+\"[^>]*>")]
    private static partial Regex RecursoExterno();
}
