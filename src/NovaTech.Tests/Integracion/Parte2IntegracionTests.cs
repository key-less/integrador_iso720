using System.Net;
using Microsoft.EntityFrameworkCore;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;

namespace NovaTech.Tests.Integracion;

public class Parte2IntegracionTests : IClassFixture<NovaTechWebFactory>
{
    private readonly NovaTechWebFactory _factory;

    public Parte2IntegracionTests(NovaTechWebFactory factory)
    {
        _factory = factory;
    }

    private async Task<(int ClienteId, int ProductoId)> SembrarAsync(string sufijo, int stock = 10)
    {
        return await _factory.EnContextoAsync(async ctx =>
        {
            var cat = new Categoria { Nombre = "Cat " + sufijo };
            var prod = new Producto { Categoria = cat, CodigoSKU = "HTTP-" + sufijo, Nombre = "Producto " + sufijo, PrecioUnitario = 100m, CostoUnitario = 40m, Inventario = new Inventario { CantidadStock = stock } };
            var cli = new Cliente { NumeroDocumento = "D" + sufijo, TipoDocumento = TipoDocumento.Pasaporte, NombreCompleto = "Cliente " + sufijo, Email = sufijo + "@t.com", Telefono = "1", LimiteCredito = 10_000m };
            ctx.AddRange(prod, cli);
            await ctx.SaveChangesAsync();
            return (cli.Id, prod.Id);
        });
    }

    private static Dictionary<string, string> FormularioVenta(int clienteId, int productoId, int cantidad, Guid clave, string pago = "Efectivo") => new()
    {
        ["ClaveOperacion"] = clave.ToString(),
        ["ClienteId"] = clienteId.ToString(),
        ["MetodoPago"] = pago,
        ["DiasCredito"] = "30",
        ["accion"] = "previsualizar",
        ["Lineas[0].ProductoId"] = productoId.ToString(),
        ["Lineas[0].Cantidad"] = cantidad.ToString(),
        ["Lineas[0].DescuentoPorcentaje"] = "0"
    };

    [Theory]
    [InlineData("/Facturacion/CuentasPorCobrar")]
    [InlineData("/Reportes/CuentasPorCobrar")]
    [InlineData("/Permisos")]
    [InlineData("/Usuarios")]
    [InlineData("/Inventario")]
    [InlineData("/Reportes/Inventario")]
    public async Task Vendedor_NoPuedeAccederAZonasDeSupervision(string ruta)
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);

        var respuesta = await cliente.GetAsync(ruta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        respuesta.Headers.Location!.OriginalString.Should().StartWith("https://localhost/Account/AccessDenied");
    }

    [Theory]
    [InlineData("/Facturacion/Nueva")]
    [InlineData("/Facturacion/Prefacturas")]
    [InlineData("/Facturacion/NotasCredito")]
    [InlineData("/Facturacion")]
    [InlineData("/Reportes")]
    [InlineData("/Reportes/Ventas")]
    [InlineData("/Reportes/ProductosVendidos")]
    public async Task Vendedor_PuedeUsarSusModulos(string ruta)
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);

        (await cliente.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("/Facturacion/CuentasPorCobrar")]
    [InlineData("/Reportes/CuentasPorCobrar")]
    [InlineData("/Permisos")]
    public async Task SinSesion_RedirigeALogin(string ruta)
    {
        var respuesta = await _factory.CrearCliente().GetAsync(ruta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        respuesta.Headers.Location!.OriginalString.Should().Contain("/Account/Login");
    }

    [Fact]
    public async Task Supervisor_NoPuedeDesactivarClientesNiGestionarUsuarios()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);
        var (clienteId, _) = await SembrarAsync("sup1");

        var toggle = await NovaTechWebFactory.EnviarFormularioAsync(cliente, $"/Clientes/ToggleStatus/{clienteId}", new Dictionary<string, string>());
        var usuarios = await cliente.GetAsync("/Usuarios");

        toggle.StatusCode.Should().Be(HttpStatusCode.Redirect);
        toggle.Headers.Location!.OriginalString.Should().Contain("AccessDenied");
        usuarios.Headers.Location!.OriginalString.Should().Contain("AccessDenied");
        (await _factory.EnContextoAsync(c => c.Clientes.AnyAsync(x => x.Id == clienteId && x.IsActive))).Should().BeTrue();
    }

    private Task<int> ExistenciaAsync(int productoId) =>
        _factory.EnContextoAsync(c => c.Inventarios.Where(i => i.ProductoId == productoId).Select(i => i.CantidadStock).SingleAsync());

    [Fact]
    public async Task Facturar_PrefacturaVistaPreviaYEmision_DescuentaInventarioYCreaFacturaElectronica()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var (clienteId, productoId) = await SembrarAsync("venta1");

        var guardar = await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Facturacion/Nueva", FormularioVenta(clienteId, productoId, 3, Guid.NewGuid()));

        guardar.StatusCode.Should().Be(HttpStatusCode.Redirect);
        guardar.Headers.Location!.OriginalString.Should().Contain("/Facturacion/VistaPrevia/");
        (await ExistenciaAsync(productoId)).Should().Be(10, "guardar la prefactura no descuenta inventario");
        (await _factory.EnContextoAsync(c => c.Facturas.CountAsync(f => f.Venta.ClienteId == clienteId))).Should().Be(0);

        var ventaId = guardar.Headers.Location.OriginalString.Split('/').Last();
        var previa = await cliente.GetStringAsync($"/Facturacion/VistaPrevia/{ventaId}");
        previa.Should().Contain("PREFACTURA").And.Contain("Espera la autorización de un supervisor")
            .And.NotContain($"action=\"/Facturacion/Emitir/{ventaId}\"", "quien vende no autoriza su venta");

        var supervisor = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);
        (await supervisor.GetStringAsync($"/Facturacion/VistaPrevia/{ventaId}")).Should()
            .Contain($"action=\"/Facturacion/Emitir/{ventaId}\"").And.Contain($"action=\"/Facturacion/Rechazar/{ventaId}\"");
        var emitir = await NovaTechWebFactory.EnviarFormularioAsync(supervisor, $"/Facturacion/Emitir/{ventaId}", new Dictionary<string, string>());

        emitir.StatusCode.Should().Be(HttpStatusCode.Redirect);
        emitir.Headers.Location!.OriginalString.Should().Contain("/Facturacion/Details/");
        (await ExistenciaAsync(productoId)).Should().Be(7);
        var factura = await _factory.EnContextoAsync(c => c.Facturas.Include(f => f.Comprobantes).SingleAsync(f => f.Venta.ClienteId == clienteId));
        factura.NCF.Should().StartWith("E32").And.HaveLength(13);
        factura.Comprobantes.Single().EstadoDgii.Should().Be(EstadoDgii.Aceptado);

        var detalle = await cliente.GetStringAsync(emitir.Headers.Location.OriginalString);
        detalle.Should().Contain(factura.NCF).And.Contain("data:image/png;base64,").And.Contain("Código de seguridad");
    }

    [Fact]
    public async Task FacturaEmitida_SeDescargaEnPdfYXmlFirmado()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var (clienteId, productoId) = await SembrarAsync("pdf1");
        var facturaId = await FacturarAsync(cliente, clienteId, productoId, 1);
        var supervisor = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);

        var pdf = await cliente.GetAsync($"/Facturacion/Pdf/{facturaId}");
        var xml = await supervisor.GetAsync($"/Facturacion/Xml/{facturaId}");

        pdf.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        (await pdf.Content.ReadAsByteArrayAsync()).Take(4).Should().Equal((byte)'%', (byte)'P', (byte)'D', (byte)'F');
        xml.Content.Headers.ContentType!.MediaType.Should().Be("application/xml");
        NovaTech.Application.Ecf.FirmadorXml.Verificar(await xml.Content.ReadAsStringAsync()).Should().BeTrue();
    }

    [Fact]
    public async Task TC216_Emitir_ConTotalConfirmadoDesactualizado_NoCreaFactura()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var (clienteId, productoId) = await SembrarAsync("precio1");
        var guardar = await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Facturacion/Nueva",
            FormularioVenta(clienteId, productoId, 2, Guid.NewGuid()));
        var ventaId = guardar.Headers.Location!.OriginalString.Split('/').Last();
        var supervisor = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);
        var html = await supervisor.GetStringAsync($"/Facturacion/VistaPrevia/{ventaId}");
        var total = System.Text.RegularExpressions.Regex.Match(html, "name=\"totalConfirmado\" value=\"([^\"]+)\"");
        total.Success.Should().BeTrue("la vista previa debe enviar el total que el usuario confirmó");
        await _factory.EnContextoAsync(c => c.Productos.Where(p => p.Id == productoId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.PrecioUnitario, 120m)));

        var emitir = await NovaTechWebFactory.EnviarFormularioAsync(supervisor, $"/Facturacion/Emitir/{ventaId}",
            new Dictionary<string, string> { ["totalConfirmado"] = total.Groups[1].Value });

        emitir.StatusCode.Should().Be(HttpStatusCode.Redirect);
        emitir.Headers.Location!.OriginalString.Should().Contain("/Facturacion/VistaPrevia/");
        (await _factory.EnContextoAsync(c => c.Facturas.CountAsync(f => f.Venta.ClienteId == clienteId))).Should().Be(0);
        (await ExistenciaAsync(productoId)).Should().Be(10);
    }

    /// <summary><paramref name="cliente"/> guarda la prefactura y otra persona la autoriza (el Administrador). Devuelve el id de la factura.</summary>
    private async Task<int> FacturarAsync(HttpClient cliente, int clienteId, int productoId, int cantidad)
    {
        var guardar = await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Facturacion/Nueva", FormularioVenta(clienteId, productoId, cantidad, Guid.NewGuid()));
        var ventaId = guardar.Headers.Location!.OriginalString.Split('/').Last();
        var autorizador = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);
        var emitir = await NovaTechWebFactory.EnviarFormularioAsync(autorizador, $"/Facturacion/Emitir/{ventaId}", new Dictionary<string, string>());
        emitir.Headers.Location!.OriginalString.Should().Contain("/Facturacion/Details/");
        return int.Parse(emitir.Headers.Location.OriginalString.Split('/').Last());
    }

    [Fact]
    public async Task DobleEnvioConLaMismaClave_NoDuplicaLaPrefactura_YEmitirDosVecesNoDescuentaDosVeces()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var (clienteId, productoId) = await SembrarAsync("doble1");
        var clave = Guid.NewGuid();

        var primera = await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Facturacion/Nueva", FormularioVenta(clienteId, productoId, 1, clave));
        await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Facturacion/Nueva", FormularioVenta(clienteId, productoId, 1, clave));
        (await _factory.EnContextoAsync(c => c.Ventas.CountAsync(v => v.ClienteId == clienteId))).Should().Be(1);

        var ventaId = primera.Headers.Location!.OriginalString.Split('/').Last();
        var supervisor = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);
        await NovaTechWebFactory.EnviarFormularioAsync(supervisor, $"/Facturacion/Emitir/{ventaId}", new Dictionary<string, string>());
        var segunda = await NovaTechWebFactory.EnviarFormularioAsync(supervisor, $"/Facturacion/Emitir/{ventaId}", new Dictionary<string, string>());

        segunda.Headers.Location!.OriginalString.Should().Contain("/Facturacion/VistaPrevia/", "la segunda emisión se rechaza");
        (await _factory.EnContextoAsync(c => c.Facturas.CountAsync(f => f.Venta.ClienteId == clienteId))).Should().Be(1);
        (await ExistenciaAsync(productoId)).Should().Be(9);
    }

    [Fact]
    public async Task EmitirSinExistenciaSuficiente_SeRechaza_YLaPrefacturaQuedaIntacta()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var (clienteId, productoId) = await SembrarAsync("stock1", stock: 2);

        var guardar = await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Facturacion/Nueva", FormularioVenta(clienteId, productoId, 5, Guid.NewGuid()));
        var ventaId = guardar.Headers.Location!.OriginalString.Split('/').Last();
        (await cliente.GetStringAsync($"/Facturacion/VistaPrevia/{ventaId}")).Should().Contain("No hay existencia suficiente")
            .And.NotContain("hay 2", "el vendedor no ve la cantidad en existencia");
        var supervisor = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);
        (await supervisor.GetStringAsync($"/Facturacion/VistaPrevia/{ventaId}")).Should().Contain("Existencia insuficiente", "quien autoriza ve la cantidad");

        var emitir = await NovaTechWebFactory.EnviarFormularioAsync(supervisor, $"/Facturacion/Emitir/{ventaId}", new Dictionary<string, string>());

        emitir.Headers.Location!.OriginalString.Should().Contain($"/Facturacion/VistaPrevia/{ventaId}");
        (await _factory.EnContextoAsync(c => c.Ventas.Where(v => v.ClienteId == clienteId).Select(v => v.EstadoVenta).SingleAsync())).Should().Be(EstadoVenta.Pendiente);
        (await _factory.EnContextoAsync(c => c.Facturas.CountAsync(f => f.Venta.ClienteId == clienteId))).Should().Be(0);
        (await ExistenciaAsync(productoId)).Should().Be(2);
    }

    [Fact]
    public async Task PrefacturaConCantidadInvalida_FallaLaValidacionDeServidor()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var (clienteId, productoId) = await SembrarAsync("valid1");

        var respuesta = await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Facturacion/Nueva", FormularioVenta(clienteId, productoId, -4, Guid.NewGuid()));

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await respuesta.Content.ReadAsStringAsync()).Should().Contain("La cantidad debe estar entre 1 y 9999");
        (await _factory.EnContextoAsync(c => c.Ventas.CountAsync(v => v.ClienteId == clienteId))).Should().Be(0);
    }

    [Fact]
    public async Task Prefactura_SeEditaYSeBorra_SinDejarRastroEnInventario()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var (clienteId, productoId) = await SembrarAsync("edit1");
        var guardar = await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Facturacion/Nueva", FormularioVenta(clienteId, productoId, 2, Guid.NewGuid()));
        var ventaId = int.Parse(guardar.Headers.Location!.OriginalString.Split('/').Last());

        var version = await _factory.EnContextoAsync(c => c.Ventas.Where(v => v.Id == ventaId).Select(v => v.RowVersion).SingleAsync());
        var cambios = FormularioVenta(clienteId, productoId, 4, Guid.NewGuid());
        cambios["RowVersion"] = Convert.ToBase64String(version);
        var editar = await NovaTechWebFactory.EnviarFormularioAsync(cliente, $"/Facturacion/Editar/{ventaId}", cambios);

        editar.StatusCode.Should().Be(HttpStatusCode.Redirect);
        (await _factory.EnContextoAsync(c => c.DetallesVenta.Where(d => d.VentaId == ventaId).Select(d => d.Cantidad).SingleAsync())).Should().Be(4);
        (await cliente.GetStringAsync("/Facturacion/Prefacturas")).Should().Contain($"action=\"/Facturacion/Eliminar/{ventaId}\"");

        var borrar = await NovaTechWebFactory.EnviarFormularioAsync(cliente, $"/Facturacion/Eliminar/{ventaId}", new Dictionary<string, string>());

        borrar.StatusCode.Should().Be(HttpStatusCode.Redirect);
        (await _factory.EnContextoAsync(c => c.Ventas.AnyAsync(v => v.Id == ventaId))).Should().BeFalse();
        (await ExistenciaAsync(productoId)).Should().Be(10);
    }

    [Fact]
    public async Task VendedorNoPuedeVerDocumentosDeOtroPorUrlDirecta()
    {
        var supervisor = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);
        var vendedor = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var (clienteId, productoId) = await SembrarAsync("idor1");
        var facturaId = await FacturarAsync(supervisor, clienteId, productoId, 1);
        var borrador = await NovaTechWebFactory.EnviarFormularioAsync(supervisor, "/Facturacion/Nueva", FormularioVenta(clienteId, productoId, 1, Guid.NewGuid()));
        var borradorId = borrador.Headers.Location!.OriginalString.Split('/').Last();

        (await supervisor.GetAsync($"/Facturacion/Details/{facturaId}")).StatusCode.Should().Be(HttpStatusCode.OK);
        foreach (var ruta in new[] { $"/Facturacion/Details/{facturaId}", $"/Facturacion/Pdf/{facturaId}", $"/Facturacion/VistaPrevia/{borradorId}", $"/Facturacion/Editar/{borradorId}" })
        {
            (await vendedor.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.NotFound, ruta);
        }

        // El XML firmado exige Facturacion.Emitir, que el vendedor ya no tiene: ni siquiera llega a buscar la factura.
        (await vendedor.GetAsync($"/Facturacion/Xml/{facturaId}")).Headers.Location!.OriginalString.Should().Contain("/Account/AccessDenied");

        var emitirAjeno = await NovaTechWebFactory.EnviarFormularioAsync(vendedor, $"/Facturacion/Emitir/{borradorId}", new Dictionary<string, string>());
        emitirAjeno.Headers.Location!.OriginalString.Should().Contain("/Account/AccessDenied", "el vendedor no autoriza ventas");
        (await _factory.EnContextoAsync(c => c.Facturas.CountAsync(f => f.Venta.ClienteId == clienteId))).Should().Be(1, "el vendedor no pudo emitir el borrador ajeno");
    }

    [Fact]
    public async Task TC252_Web_SupervisorRechazaConMotivo_YNoPuedeAutorizarSuPropiaVenta()
    {
        var vendedor = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var supervisor = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);
        var (clienteId, productoId) = await SembrarAsync("rech1");
        var delVendedor = (await NovaTechWebFactory.EnviarFormularioAsync(vendedor, "/Facturacion/Nueva", FormularioVenta(clienteId, productoId, 2, Guid.NewGuid())))
            .Headers.Location!.OriginalString.Split('/').Last();
        var delSupervisor = (await NovaTechWebFactory.EnviarFormularioAsync(supervisor, "/Facturacion/Nueva", FormularioVenta(clienteId, productoId, 1, Guid.NewGuid())))
            .Headers.Location!.OriginalString.Split('/').Last();

        var rechazo = await NovaTechWebFactory.EnviarFormularioAsync(supervisor, $"/Facturacion/Rechazar/{delVendedor}",
            new Dictionary<string, string> { ["motivo"] = "Cliente sin documentos" });

        rechazo.Headers.Location!.OriginalString.Should().Contain("/Facturacion/Prefacturas");
        (await _factory.EnContextoAsync(c => c.Ventas.Where(v => v.Id == int.Parse(delVendedor)).Select(v => v.EstadoVenta).SingleAsync()))
            .Should().Be(EstadoVenta.Rechazada);

        var propia = await supervisor.GetStringAsync($"/Facturacion/VistaPrevia/{delSupervisor}");
        propia.Should().NotContain($"action=\"/Facturacion/Emitir/{delSupervisor}\"").And.Contain("No puede autorizar su propia venta");
        var emitirPropia = await NovaTechWebFactory.EnviarFormularioAsync(supervisor, $"/Facturacion/Emitir/{delSupervisor}", new Dictionary<string, string>());
        emitirPropia.Headers.Location!.OriginalString.Should().Contain($"/Facturacion/VistaPrevia/{delSupervisor}");
        (await _factory.EnContextoAsync(c => c.Facturas.CountAsync(f => f.Venta.ClienteId == clienteId))).Should().Be(0);
        (await ExistenciaAsync(productoId)).Should().Be(10);
    }

    [Fact]
    public async Task TC253_Web_ElVendedorNoVeCantidadesEnElFormularioNiEnProductos()
    {
        var vendedor = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var supervisor = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);
        await SembrarAsync("vista1", stock: 37);

        var formulario = await vendedor.GetStringAsync("/Facturacion/Nueva");
        formulario.Should().Contain("data-disponible=\"true\"").And.NotContain("data-stock=\"37\"");
        (await vendedor.GetStringAsync("/Productos?TerminoBusqueda=vista1")).Should().Contain("Disponible").And.NotContain(">37<");

        (await supervisor.GetStringAsync("/Facturacion/Nueva")).Should().Contain("data-stock=\"37\"");
    }

    [Fact]
    public async Task TC262_Web_ElVendedorEnviaSuCuadre_LoApruebaElSupervisorYNoElVendedor()
    {
        var vendedor = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);
        var supervisor = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);
        var hoy = DateOnly.FromDateTime(NovaTech.Application.Services.HoraDominicana.Hoy()).ToString("yyyy-MM-dd");

        WebUtility.HtmlDecode(await vendedor.GetStringAsync("/Facturacion/CuadreCaja")).Should().Contain("Enviar cuadre para aprobación");
        var envio = await NovaTechWebFactory.EnviarFormularioAsync(vendedor, "/Facturacion/EnviarCuadre", new Dictionary<string, string>
        {
            ["Fecha"] = hoy,
            ["EfectivoDeclarado"] = "0",
            ["TarjetaDeclarado"] = "0",
            ["TransferenciaDeclarado"] = "0",
            ["Observacion"] = "Sin novedad"
        });

        envio.Headers.Location!.OriginalString.Should().Contain("/Facturacion/CuadreCaja");
        var cierre = await _factory.EnContextoAsync(c => c.CierresCaja.AsNoTracking().SingleAsync(x => x.Cajero.Email == NovaTechWebFactory.VendedorEmail));
        cierre.Estado.Should().Be(EstadoCierreCaja.Pendiente);
        WebUtility.HtmlDecode(await vendedor.GetStringAsync("/Facturacion/CuadreCaja"))
            .Should().Contain("Pendiente de aprobación").And.NotContain("Enviar cuadre para aprobación");
        (await supervisor.GetStringAsync("/Facturacion/CierresCaja")).Should().Contain($"/Facturacion/CierreCaja/{cierre.Id}");

        var delVendedor = await NovaTechWebFactory.EnviarFormularioAsync(vendedor, $"/Facturacion/AprobarCuadre/{cierre.Id}", new Dictionary<string, string>());
        delVendedor.Headers.Location!.OriginalString.Should().Contain("AccessDenied");

        var aprobacion = await NovaTechWebFactory.EnviarFormularioAsync(supervisor, $"/Facturacion/AprobarCuadre/{cierre.Id}", new Dictionary<string, string>());

        aprobacion.Headers.Location!.OriginalString.Should().Contain($"/Facturacion/CierreCaja/{cierre.Id}");
        (await _factory.EnContextoAsync(c => c.CierresCaja.Where(x => x.Id == cierre.Id).Select(x => x.Estado).SingleAsync()))
            .Should().Be(EstadoCierreCaja.Aprobado);
    }

    [Theory]
    [InlineData("/Ventas")]
    [InlineData("/Ventas/Create")]
    public async Task ElModuloVentasYaNoExiste(string ruta)
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);

        (await cliente.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("Pdf", "application/pdf")]
    [InlineData("Excel", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    public async Task ExportarReporte_DevuelveArchivoYRegistraAuditoria(string formato, string tipo)
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);

        var respuesta = await cliente.GetAsync($"/Reportes/Inventario?formato={formato}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be(tipo);
        (await respuesta.Content.ReadAsByteArrayAsync()).Length.Should().BeGreaterThan(500);
        (await _factory.EnContextoAsync(c => c.RegistrosAuditoria.AnyAsync(a => a.Accion == "ReporteExportado" && a.EntidadId == "Inventario"))).Should().BeTrue();
    }

    [Fact]
    public async Task ReporteConRangoInvalido_MuestraErrorYNoGeneraDatos()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.SupervisorEmail);

        var respuesta = await cliente.GetAsync("/Reportes/Ventas?Desde=2026-10-31&Hasta=2026-10-01");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await respuesta.Content.ReadAsStringAsync()).Should().Contain("La fecha inicial no puede ser posterior");
    }

    [Fact]
    public async Task LasRespuestasIncluyenEncabezadosDeSeguridad()
    {
        var respuesta = await _factory.CrearCliente().GetAsync("/Account/Login");

        respuesta.Headers.GetValues("X-Content-Type-Options").Should().Contain("nosniff");
        respuesta.Headers.GetValues("X-Frame-Options").Should().Contain("DENY");
        respuesta.Headers.GetValues("Content-Security-Policy").Single().Should().Contain("frame-ancestors 'none'").And.NotContain("script-src 'self' 'unsafe-inline'");
    }
}
