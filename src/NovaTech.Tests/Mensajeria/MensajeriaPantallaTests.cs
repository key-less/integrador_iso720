using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NovaTech.Application.Mensajeria;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Tests.Integracion;

namespace NovaTech.Tests.Mensajeria;

/// <summary>
/// Pantalla Mensajería (<c>/Mensajeria</c>, política AdminOnly): las vistas Razor se resuelven en tiempo de
/// ejecución, así que solo una petición real comprueba que la vista existe y renderiza con datos.
/// </summary>
public class MensajeriaPantallaTests : IClassFixture<NovaTechWebFactory>
{
    private readonly NovaTechWebFactory _factory;

    public MensajeriaPantallaTests(NovaTechWebFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task TC106_Administrador_VeLaPantallaConElOutboxLosProcesadosLasNotificacionesYElResumen()
    {
        var eventoId = Guid.NewGuid();
        var eventoProcesado = Guid.NewGuid();
        await _factory.EnContextoAsync(async ctx =>
        {
            ctx.MensajesSalida.Add(new MensajeSalida
            {
                EventoId = eventoId,
                Tipo = "VentaRealizada",
                ClaveEnrutamiento = "venta.realizada",
                Contenido = "{\"numeroVenta\":\"VEN-PANTALLA-1\",\"total\":1180.50}",
                Intentos = 2,
                UltimoError = "TimeoutException: broker caído"
            });
            ctx.MensajesProcesados.Add(new MensajeProcesado { EventoId = eventoProcesado, Tipo = "VentaRealizada", Consumidor = "NovaTech.Worker.Auditoria" });
            ctx.NotificacionesVenta.Add(new NotificacionVenta
            {
                EventoId = eventoProcesado,
                VentaId = 4242,
                ClienteEmail = "cliente.pantalla@test.com",
                Asunto = "Factura FAC-PANTALLA",
                RutaArchivo = "FAC-PANTALLA.eml"
            });
            ctx.ResumenesVentasDiarios.Add(new ResumenVentasDiario { Fecha = new DateTime(2026, 11, 20), Cantidad = 3, Total = 3540m });
            return await ctx.SaveChangesAsync();
        });
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);

        var respuesta = await cliente.GetAsync("/Mensajeria");
        var html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        html.Should().Contain("Mensajería")
            .And.Contain("VEN-PANTALLA-1", "el outbox muestra el número de venta del evento")
            .And.Contain("TimeoutException: broker caído", "los errores de publicación son visibles")
            .And.Contain(eventoProcesado.ToString())
            .And.Contain("cliente.pantalla@test.com")
            .And.Contain("Factura FAC-PANTALLA")
            .And.Contain("/Mensajeria/Correo/", "cada notificación enlaza a su .eml")
            .And.Contain("http://localhost:15672", "enlace a la consola de RabbitMQ")
            .And.Contain("Mensajeria:Habilitada = false", "en Testing el publicador está apagado y la pantalla lo avisa");
    }

    [Fact]
    public async Task TC107_Administrador_VeLaPantallaVaciaSinFallar()
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);

        var respuesta = await cliente.GetAsync("/Mensajeria");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(NovaTechWebFactory.VendedorEmail)]
    [InlineData(NovaTechWebFactory.SupervisorEmail)]
    public async Task TC108_VendedorYSupervisor_Reciben_AccessDenied(string email)
    {
        var cliente = await _factory.CrearClienteAutenticadoAsync(email);

        var pantalla = await cliente.GetAsync("/Mensajeria");
        var correo = await cliente.GetAsync("/Mensajeria/Correo/1");

        pantalla.StatusCode.Should().Be(HttpStatusCode.Redirect);
        pantalla.Headers.Location!.OriginalString.Should().StartWith("https://localhost/Account/AccessDenied");
        correo.StatusCode.Should().Be(HttpStatusCode.Redirect);
        correo.Headers.Location!.OriginalString.Should().StartWith("https://localhost/Account/AccessDenied");
    }

    [Fact]
    public async Task TC109_SinSesion_SeRedirigeAlLogin()
    {
        var respuesta = await _factory.CrearCliente().GetAsync("/Mensajeria");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect);
        respuesta.Headers.Location!.OriginalString.Should().Contain("/Account/Login");
    }

    [Fact]
    public async Task TC110_ElMenuMuestraMensajeriaSoloAlAdministrador()
    {
        var admin = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);
        var vendedor = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);

        (await admin.GetStringAsync("/")).Should().Contain("href=\"/Mensajeria\"");
        (await vendedor.GetStringAsync("/")).Should().NotContain("href=\"/Mensajeria\"");
    }

    [Fact]
    public void TC111_ElPublicadorDelOutboxEstaApagadoEnTesting()
    {
        using var scope = _factory.Services.CreateScope();

        scope.ServiceProvider.GetRequiredService<IOptions<MensajeriaOptions>>().Value.Habilitada
            .Should().BeFalse("en Testing los eventos esperan en el outbox y nada intenta hablar con un broker");
    }

    [Fact]
    public async Task TC112_DescargarElCorreo_DevuelveElEmlYSiFaltaElArchivoVuelveALaPantalla()
    {
        var carpeta = CarpetaCorreos();
        Directory.CreateDirectory(carpeta);
        var nombre = $"TC112-{Guid.NewGuid():N}.eml";
        var ruta = Path.Combine(carpeta, nombre);
        await File.WriteAllTextAsync(ruta, "From: prueba@novatech.com.do\r\nSubject: Factura de prueba\r\n\r\ncuerpo");
        try
        {
            var (conArchivo, sinArchivo) = await _factory.EnContextoAsync(async ctx =>
            {
                var a = new NotificacionVenta { EventoId = Guid.NewGuid(), VentaId = 1, ClienteEmail = "a@test.com", Asunto = "Con archivo", RutaArchivo = nombre };
                var b = new NotificacionVenta { EventoId = Guid.NewGuid(), VentaId = 2, ClienteEmail = "b@test.com", Asunto = "Sin archivo", RutaArchivo = $"no-existe-{Guid.NewGuid():N}.eml" };
                ctx.NotificacionesVenta.AddRange(a, b);
                await ctx.SaveChangesAsync();
                return (a.Id, b.Id);
            });
            var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);

            var descarga = await cliente.GetAsync($"/Mensajeria/Correo/{conArchivo}");
            var faltante = await cliente.GetAsync($"/Mensajeria/Correo/{sinArchivo}");
            var inexistente = await cliente.GetAsync("/Mensajeria/Correo/999999");

            descarga.StatusCode.Should().Be(HttpStatusCode.OK);
            descarga.Content.Headers.ContentType!.MediaType.Should().Be("message/rfc822");
            (await descarga.Content.ReadAsStringAsync()).Should().Contain("Subject: Factura de prueba");
            faltante.StatusCode.Should().Be(HttpStatusCode.Redirect, "sin archivo se vuelve a la pantalla con un aviso");
            faltante.Headers.Location!.OriginalString.Should().EndWith("/Mensajeria");
            inexistente.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }
        finally
        {
            File.Delete(ruta);
        }
    }

    [Fact]
    public async Task TC113_DescargarElCorreo_UnaRutaManipuladaNoLeeOtrosArchivosDelDisco()
    {
        // Un archivo real fuera de la carpeta de correos, alcanzable con "..": el controlador debe reducirlo a nombre.
        var fuera = Path.Combine(Path.GetTempPath(), $"TC113-{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(fuera, "secreto");
        try
        {
            var id = await _factory.EnContextoAsync(async ctx =>
            {
                var n = new NotificacionVenta { EventoId = Guid.NewGuid(), VentaId = 3, ClienteEmail = "c@test.com", Asunto = "Manipulada", RutaArchivo = fuera };
                ctx.NotificacionesVenta.Add(n);
                await ctx.SaveChangesAsync();
                return n.Id;
            });
            var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);

            var respuesta = await cliente.GetAsync($"/Mensajeria/Correo/{id}");

            respuesta.StatusCode.Should().Be(HttpStatusCode.Redirect, "el archivo no está en la carpeta de correos");
            (await respuesta.Content.ReadAsStringAsync()).Should().NotContain("secreto");
        }
        finally
        {
            File.Delete(fuera);
        }
    }

    /// <summary>
    /// Revisión adversarial: todas las pruebas del outbox armaban EmisionService a mano con la bandeja. Esta comprueba
    /// el cableado real de la Web (el parámetro opcional IBandejaSalida resuelto por DI): una venta emitida por HTTP
    /// deja su VentaRealizada en el outbox, pendiente porque en Testing el publicador está apagado.
    /// </summary>
    [Fact]
    public async Task TC122_UnaVentaEmitidaPorLaWeb_DejaSuVentaRealizadaEnElOutbox()
    {
        var sufijo = Guid.NewGuid().ToString("N")[..8];
        var (clienteId, productoId) = await _factory.EnContextoAsync(async ctx =>
        {
            var producto = new Producto
            {
                Categoria = new Categoria { Nombre = "Cat MQ " + sufijo },
                CodigoSKU = "MQ-" + sufijo,
                Nombre = "Producto MQ " + sufijo,
                PrecioUnitario = 100m,
                CostoUnitario = 40m,
                Inventario = new Inventario { CantidadStock = 10 }
            };
            var clienteVenta = new Cliente
            {
                NumeroDocumento = "MQ" + sufijo,
                TipoDocumento = TipoDocumento.Pasaporte,
                NombreCompleto = "Cliente MQ " + sufijo,
                Email = sufijo + "@mq.com",
                Telefono = "1",
                LimiteCredito = 10_000m
            };
            ctx.AddRange(producto, clienteVenta);
            await ctx.SaveChangesAsync();
            return (clienteVenta.Id, producto.Id);
        });
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);

        var guardar = await NovaTechWebFactory.EnviarFormularioAsync(cliente, "/Facturacion/Nueva", new Dictionary<string, string>
        {
            ["ClaveOperacion"] = Guid.NewGuid().ToString(),
            ["ClienteId"] = clienteId.ToString(),
            ["MetodoPago"] = "Efectivo",
            ["DiasCredito"] = "30",
            ["accion"] = "previsualizar",
            ["Lineas[0].ProductoId"] = productoId.ToString(),
            ["Lineas[0].Cantidad"] = "2",
            ["Lineas[0].DescuentoPorcentaje"] = "0"
        });
        guardar.StatusCode.Should().Be(HttpStatusCode.Redirect);
        var ventaId = int.Parse(guardar.Headers.Location!.OriginalString.Split('/').Last());
        var emitir = await NovaTechWebFactory.EnviarFormularioAsync(cliente, $"/Facturacion/Emitir/{ventaId}", new Dictionary<string, string>());
        emitir.Headers.Location!.OriginalString.Should().Contain("/Facturacion/Details/");

        var eventos = await _factory.EnContextoAsync(ctx => ctx.MensajesSalida.AsNoTracking().ToListAsync());
        var evento = eventos
            .Select(m => (Fila: m, Json: System.Text.Json.JsonDocument.Parse(m.Contenido).RootElement))
            .Where(x => x.Json.GetProperty("ventaId").GetInt32() == ventaId)
            .Should().ContainSingle("la emisión por la Web graba exactamente un evento para la venta").Subject;
        evento.Fila.Tipo.Should().Be("VentaRealizada");
        evento.Fila.PublicadoEn.Should().BeNull("en Testing el publicador del outbox está apagado");
        evento.Json.GetProperty("clienteId").GetInt32().Should().Be(clienteId);
        evento.Json.GetProperty("total").GetDecimal().Should().Be(236m, "2 x 100 + ITBIS 18 %");
    }

    private string CarpetaCorreos()
    {
        using var scope = _factory.Services.CreateScope();
        var entorno = scope.ServiceProvider.GetRequiredService<IWebHostEnvironment>();
        var opciones = scope.ServiceProvider.GetRequiredService<IOptions<MensajeriaOptions>>().Value;
        return Path.GetFullPath(Path.Combine(entorno.ContentRootPath, opciones.CarpetaCorreos));
    }
}
