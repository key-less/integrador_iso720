using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Tests.Integracion;

namespace NovaTech.Tests.Facturacion;

/// <summary>
/// Funciones nuevas de facturación de la Parte 3 (diseño §4.B) recorridas por HTTP: que cada pantalla se dibuje,
/// que cada exportación entregue el archivo correcto y que el cobro sea idempotente desde el formulario real.
/// Las vistas se resuelven por nombre en tiempo de ejecución, así que solo una prueba HTTP detecta una vista ausente.
/// </summary>
public class FuncionesFacturacionHttpTests : IClassFixture<NovaTechWebFactory>
{
    private const string TipoExcel = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private readonly NovaTechWebFactory _factory;

    public FuncionesFacturacionHttpTests(NovaTechWebFactory factory)
    {
        _factory = factory;
    }

    private Task<(int ClienteId, int ProductoId)> SembrarAsync(string sufijo) =>
        _factory.EnContextoAsync(async ctx =>
        {
            var cat = new Categoria { Nombre = "Cat " + sufijo };
            var prod = new Producto { Categoria = cat, CodigoSKU = "FB-" + sufijo, Nombre = "Producto " + sufijo, PrecioUnitario = 1_000m, CostoUnitario = 400m, Inventario = new Inventario { CantidadStock = 50 } };
            var cli = new Cliente { NumeroDocumento = "FB" + sufijo, TipoDocumento = TipoDocumento.Pasaporte, NombreCompleto = "Cliente " + sufijo, Email = sufijo + "@t.com", Telefono = "1", LimiteCredito = 100_000m };
            ctx.AddRange(prod, cli);
            await ctx.SaveChangesAsync();
            return (cli.Id, prod.Id);
        });

    /// <summary>Emite una factura a crédito por la pantalla MVC y devuelve el id de su cuenta por cobrar.</summary>
    private async Task<(int FacturaId, int CuentaId)> FacturarACreditoAsync(HttpClient cliente, int clienteId, int productoId)
    {
        var guardar = await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Facturacion/Nueva", new Dictionary<string, string>
        {
            ["ClaveOperacion"] = Guid.NewGuid().ToString(),
            ["ClienteId"] = clienteId.ToString(),
            ["MetodoPago"] = "Credito",
            ["DiasCredito"] = "30",
            ["accion"] = "previsualizar",
            ["Lineas[0].ProductoId"] = productoId.ToString(),
            ["Lineas[0].Cantidad"] = "2",
            ["Lineas[0].DescuentoPorcentaje"] = "0"
        });
        var ventaId = guardar.Headers.Location!.OriginalString.Split('/').Last();
        // Autoriza otra persona: nadie emite su propia venta.
        var autorizador = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);
        var emitir = await NovaTechWebFactory.EnviarFormularioAsync(autorizador, $"/Facturacion/Emitir/{ventaId}", new Dictionary<string, string>());
        emitir.Headers.Location!.OriginalString.Should().Contain("/Facturacion/Details/");
        var facturaId = int.Parse(emitir.Headers.Location.OriginalString.Split('/').Last());
        var cuentaId = await _factory.EnContextoAsync(c => c.CuentasPorCobrar.Where(x => x.FacturaId == facturaId).Select(x => x.Id).SingleAsync());
        return (facturaId, cuentaId);
    }

    private static Dictionary<string, string> FormularioCobro(int cuentaId, Guid clave, decimal monto = 500m) => new()
    {
        ["CuentaId"] = cuentaId.ToString(),
        ["ClaveOperacion"] = clave.ToString(),
        ["Monto"] = monto.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ["MetodoPago"] = ((int)MetodoPago.Transferencia).ToString(),
        ["Referencia"] = "TRF-001"
    };

    [Theory]
    [InlineData("/Facturacion")]
    [InlineData("/Facturacion/EstadoCuenta")]
    [InlineData("/Facturacion/CuadreCaja")]
    [InlineData("/Reportes/Antiguedad")]
    [InlineData("/Reportes/Formato607")]
    public async Task TC142_PantallasNuevas_SeDibujanParaElSupervisor(string ruta)
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);

        var respuesta = await cliente.GetAsync(ruta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, ruta);
    }

    [Fact]
    public async Task TC143_ReportesIndex_YMenu_EnlazanLasFuncionesNuevas()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);

        var reportes = await cliente.GetStringAsync("/Reportes");

        reportes.Should().Contain("href=\"/Reportes/Antiguedad\"").And.Contain("href=\"/Reportes/Formato607\"");
        reportes.Should().Contain("href=\"/Facturacion/EstadoCuenta\"").And.Contain("href=\"/Facturacion/CuadreCaja\"");
    }

    [Fact]
    public async Task TC144_CobroDobleConLaMismaClave_UnSoloPagoConReciboNumeradoYPdf()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);
        var (clienteId, productoId) = await SembrarAsync("rec1");
        var (_, cuentaId) = await FacturarACreditoAsync(cliente, clienteId, productoId);
        var clave = Guid.NewGuid();

        var primero = await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Facturacion/RegistrarPago", FormularioCobro(cuentaId, clave));
        var segundo = await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Facturacion/RegistrarPago", FormularioCobro(cuentaId, clave));

        primero.StatusCode.Should().Be(HttpStatusCode.Redirect);
        segundo.StatusCode.Should().Be(HttpStatusCode.Redirect);
        var pagos = await _factory.EnContextoAsync(c => c.Pagos.Where(p => p.CuentaPorCobrarId == cuentaId).ToListAsync());
        pagos.Should().ContainSingle("la misma clave de operación no debe cobrar dos veces");
        pagos[0].NumeroRecibo.Should().MatchRegex(@"^REC-\d{8}$");
        (await _factory.EnContextoAsync(c => c.CuentasPorCobrar.Where(x => x.Id == cuentaId).Select(x => x.SaldoPendiente).SingleAsync()))
            .Should().Be(2_360m - 500m);

        var pdf = await cliente.GetAsync($"/Facturacion/Recibo/{pagos[0].Id}");
        pdf.StatusCode.Should().Be(HttpStatusCode.OK);
        pdf.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        (await pdf.Content.ReadAsByteArrayAsync()).Take(4).Should().Equal((byte)'%', (byte)'P', (byte)'D', (byte)'F');
    }

    [Fact]
    public async Task TC145_FormularioDeCobro_LlevaClaveDeOperacionOculta()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);
        var (clienteId, productoId) = await SembrarAsync("rec2");
        await FacturarACreditoAsync(cliente, clienteId, productoId);

        var html = await cliente.GetStringAsync($"/Facturacion/CuentasPorCobrar?ClienteId={clienteId}");

        html.Should().MatchRegex("name=\"ClaveOperacion\" value=\"[0-9a-f-]{36}\"",
            "sin la clave el servicio genera una nueva en cada envío y un doble clic cobraría dos veces");
    }

    [Fact]
    public async Task TC146_EstadoDeCuenta_MuestraFacturaYReciboYSeExporta()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);
        var (clienteId, productoId) = await SembrarAsync("edc1");
        var (_, cuentaId) = await FacturarACreditoAsync(cliente, clienteId, productoId);
        await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Facturacion/RegistrarPago", FormularioCobro(cuentaId, Guid.NewGuid()));
        var recibo = await _factory.EnContextoAsync(c => c.Pagos.Where(p => p.CuentaPorCobrarId == cuentaId).Select(p => p.NumeroRecibo).SingleAsync());

        var html = await cliente.GetStringAsync($"/Facturacion/EstadoCuenta?clienteId={clienteId}");
        html.Should().Contain(recibo!);

        var pdf = await cliente.GetAsync($"/Facturacion/EstadoCuenta?clienteId={clienteId}&formato=Pdf");
        var excel = await cliente.GetAsync($"/Facturacion/EstadoCuenta?clienteId={clienteId}&formato=Excel");
        pdf.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        excel.Content.Headers.ContentType!.MediaType.Should().Be(TipoExcel);
    }

    [Fact]
    public async Task TC147_EstadoDeCuenta_ClienteInexistente_404()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);

        (await cliente.GetAsync("/Facturacion/EstadoCuenta?clienteId=999999")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task TC148_ReciboDeOtroVendedor_404()
    {
        var supervisor = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);
        var vendedor = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var (clienteId, productoId) = await SembrarAsync("rec3");
        var (_, cuentaId) = await FacturarACreditoAsync(supervisor, clienteId, productoId);
        await NovaTechWebFactory.EnviarFormularioAsync(supervisor, "/Facturacion/RegistrarPago", FormularioCobro(cuentaId, Guid.NewGuid()));
        var pagoId = await _factory.EnContextoAsync(c => c.Pagos.Where(p => p.CuentaPorCobrarId == cuentaId).Select(p => p.Id).SingleAsync());

        (await vendedor.GetAsync($"/Facturacion/Recibo/{pagoId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("/Reportes/Antiguedad?formato=Pdf", "application/pdf")]
    [InlineData("/Reportes/Antiguedad?formato=Excel", TipoExcel)]
    [InlineData("/Reportes/Formato607?formato=Excel", TipoExcel)]
    [InlineData("/Facturacion/CuadreCaja?formato=Pdf", "application/pdf")]
    public async Task TC149_Exportaciones_DevuelvenElArchivo(string ruta, string tipo)
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);

        var respuesta = await cliente.GetAsync(ruta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, ruta);
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be(tipo);
        (await respuesta.Content.ReadAsByteArrayAsync()).Length.Should().BeGreaterThan(500);
    }

    [Fact]
    public async Task TC150_Formato607Txt_EncabezadoDelimitadoYNombreOficial()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);
        var (clienteId, productoId) = await SembrarAsync("f607");
        await FacturarACreditoAsync(cliente, clienteId, productoId);
        var periodo = NovaTech.Application.Services.HoraDominicana.Hoy().ToString("yyyy-MM");

        var respuesta = await cliente.GetAsync($"/Reportes/Formato607?Periodo={periodo}&formato=Txt");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be("text/plain");
        respuesta.Content.Headers.ContentDisposition!.FileName.Should().StartWith("DGII_F_607_").And.EndWith(".TXT");
        var lineas = Encoding.UTF8.GetString(await respuesta.Content.ReadAsByteArrayAsync()).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        var encabezado = lineas[0].Split('|');
        encabezado[0].Should().Be("607");
        encabezado[2].Should().Be(periodo.Replace("-", ""));
        int.Parse(encabezado[3]).Should().Be(lineas.Length - 1, "el encabezado declara la cantidad de registros que siguen");
        lineas.Length.Should().BeGreaterThan(1);
    }

    [Fact]
    public async Task TC151_Formato607EnPdf_SeRechaza()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);

        (await cliente.GetAsync("/Reportes/Formato607?formato=Pdf")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task TC152_Vendedor_NoAccedeAlFormato607NiALaAntiguedad()
    {
        var vendedor = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);

        foreach (var ruta in new[] { "/Reportes/Formato607", "/Reportes/Antiguedad" })
        {
            var respuesta = await vendedor.GetAsync(ruta);
            respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect, ruta);
            respuesta.Headers.Location!.OriginalString.Should().Contain("AccessDenied", ruta);
        }
    }

    [Fact]
    public async Task TC181_EstadoDeCuenta_MuestraLaFechaLocalDelMovimiento_SinConvertirlaDosVeces()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);
        var (clienteId, productoId) = await SembrarAsync("edc2");
        var (facturaId, _) = await FacturarACreditoAsync(cliente, clienteId, productoId);
        // 01:30 hora dominicana de hace 15 días (05:30 UTC): con una doble conversión se vería como el día anterior a las 21:30.
        var dia = NovaTech.Application.Services.HoraDominicana.Hoy().AddDays(-15);
        var emisionUtc = dia.AddHours(1.5) - NovaTech.Application.Services.HoraDominicana.Desfase;
        await _factory.EnContextoAsync(async c =>
        {
            await c.Facturas.Where(f => f.Id == facturaId).ExecuteUpdateAsync(s => s.SetProperty(f => f.FechaEmision, emisionUtc));
            return 0;
        });
        var desde = dia.AddDays(-5).ToString("yyyy-MM-dd");
        var hasta = dia.AddDays(5).ToString("yyyy-MM-dd");

        var html = await cliente.GetStringAsync($"/Facturacion/EstadoCuenta?clienteId={clienteId}&desde={desde}&hasta={hasta}");

        html.Should().Contain($"<td>{dia:dd/MM/yyyy}</td>");
        html.Should().NotContain($"<td>{dia.AddDays(-1):dd/MM/yyyy}</td>");
    }

    [Fact]
    public async Task TC182_EstadoDeCuenta_LaRutaDelContratoConElClienteEnLaRuta_MuestraSuEstadoYSeExporta()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);
        var (clienteId, productoId) = await SembrarAsync("edc3");
        var (_, cuentaId) = await FacturarACreditoAsync(cliente, clienteId, productoId);
        await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Facturacion/RegistrarPago", FormularioCobro(cuentaId, Guid.NewGuid()));
        var recibo = await _factory.EnContextoAsync(c => c.Pagos.Where(p => p.CuentaPorCobrarId == cuentaId).Select(p => p.NumeroRecibo).SingleAsync());

        // Diseño §4.B.2: /Facturacion/EstadoCuenta/{clienteId}?desde=&hasta=
        var html = await cliente.GetStringAsync($"/Facturacion/EstadoCuenta/{clienteId}");
        var pdf = await cliente.GetAsync($"/Facturacion/EstadoCuenta/{clienteId}?formato=Pdf");

        html.Should().Contain(recibo!, "el cliente viene en la ruta, no en la cadena de consulta");
        html.Should().Contain($"href=\"/Facturacion/EstadoCuenta/{clienteId}?formato=Pdf\"", "la exportación conserva el cliente de la ruta");
        pdf.StatusCode.Should().Be(HttpStatusCode.OK);
        pdf.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        (await cliente.GetAsync("/Facturacion/EstadoCuenta/999999")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
