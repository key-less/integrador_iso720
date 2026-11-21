using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NovaTech.Domain.Enums;
using NovaTech.Mensajeria;
using NovaTech.Tests.Helpers;
using NovaTech.Worker.Correo;
using NovaTech.Worker.Herramientas;
using NovaTech.Worker.Procesamiento;

namespace NovaTech.Tests.Mensajeria;

/// <summary>Topología, encabezados, correo simulado y las herramientas de demostración del Worker.</summary>
public class ContratosYHerramientasTests
{
    [Fact]
    public void TC96_Topologia_LaPrincipalMuereEnLaDlqYElReintentoVuelveALaPrincipalTrasCincoSegundos()
    {
        var colas = Topologia.Colas.ToDictionary(c => c.Nombre);

        colas[Topologia.ColaAuditoria].Argumentos["x-dead-letter-exchange"].Should().Be(Topologia.ExchangeMuertos);
        colas[Topologia.ColaAuditoria].Argumentos["x-dead-letter-routing-key"].Should().Be(Topologia.ColaDlq);
        colas[Topologia.ColaReintento].Argumentos["x-message-ttl"].Should().Be(5000);
        colas[Topologia.ColaReintento].Argumentos["x-dead-letter-exchange"].Should().Be("", "el exchange por defecto enruta por nombre de cola");
        colas[Topologia.ColaReintento].Argumentos["x-dead-letter-routing-key"].Should().Be(Topologia.ColaAuditoria);
        Topologia.Enlaces.Should().Contain(new Topologia.Enlace("novatech.auditoria.ventas", "novatech.ventas", "venta.realizada"));
        Topologia.Enlaces.Should().Contain(new Topologia.Enlace(Topologia.ColaDlq, Topologia.ExchangeMuertos, Topologia.ColaDlq));
        Topologia.Exchanges.Should().Contain(new Topologia.DeclaracionExchange("novatech.ventas", "topic"));
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData(2, 2)]
    [InlineData(3L, 3)]
    [InlineData((byte)1, 1)]
    [InlineData("2", 2)]
    [InlineData(-4, 0)]
    [InlineData("basura", 0)]
    public void TC97_LeerIntento_AceptaLasFormasEnQueRabbitMqEntregaElEncabezado(object? valor, int esperado)
    {
        var encabezados = valor is null ? null : new Dictionary<string, object?> { [Encabezados.Intento] = valor };

        Encabezados.LeerIntento(encabezados).Should().Be(esperado);
        Encabezados.LeerIntento(new Dictionary<string, object?> { [Encabezados.Intento] = Encoding.UTF8.GetBytes("3") }).Should().Be(3, "los textos llegan como byte[]");
    }

    [Fact]
    public void TC98_ConIntento_ConservaLosEncabezadosYDescartaXDeath()
    {
        var originales = new Dictionary<string, object?> { [Encabezados.Tipo] = "VentaRealizada", ["x-death"] = new List<object>(), [Encabezados.Intento] = 1 };

        var copia = Encabezados.ConIntento(originales, 2);

        copia[Encabezados.Intento].Should().Be(2);
        copia[Encabezados.Tipo].Should().Be("VentaRealizada");
        copia.Should().NotContainKey("x-death");
        originales[Encabezados.Intento].Should().Be(1, "no modifica los encabezados de la entrega original");
    }

    [Theory]
    [InlineData(new string[0], TipoComando.Consumir, null, 0)]
    [InlineData(new[] { "--Worker:SimularFallo=poison" }, TipoComando.Consumir, null, 1)]
    [InlineData(new[] { "--publicar-poison" }, TipoComando.PublicarPoison, null, 0)]
    [InlineData(new[] { "--publicar-duplicado" }, TipoComando.PublicarDuplicado, null, 0)]
    [InlineData(new[] { "--publicar-duplicado", "6f1c2f0e-3a0b-4c55-9d43-2f6f0d0b9a11", "--environment", "Development" }, TipoComando.PublicarDuplicado, "6f1c2f0e-3a0b-4c55-9d43-2f6f0d0b9a11", 2)]
    [InlineData(new[] { "--ayuda" }, TipoComando.Ayuda, null, 0)]
    public void TC99_ComandoWorker_SeparaLosComandosDeLaConfiguracionDelHost(string[] args, TipoComando tipo, string? eventoId, int restantes)
    {
        var comando = ComandoWorker.Interpretar(args);

        comando.Error.Should().BeNull();
        comando.Tipo.Should().Be(tipo);
        comando.EventoId.Should().Be(eventoId is null ? null : Guid.Parse(eventoId));
        comando.ArgumentosHost.Should().HaveCount(restantes);
    }

    [Fact]
    public void TC100_ComandoWorker_UnIdInvalidoEsUnError()
    {
        ComandoWorker.Interpretar(["--publicar-duplicado", "no-es-guid"]).Error.Should().Contain("no es un identificador");
    }

    [Fact]
    public async Task TC101_PublicarDuplicado_RepiteElMismoMessageIdYElWorkerLoIgnora()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        (await ArmadoMensajeria.EmisionConOutbox(e).EmitirAsync(await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1)))).Exito.Should().BeTrue();
        e.Context.ChangeTracker.Clear();
        var broker = new BrokerEnMemoria();
        await ArmadoMensajeria.Outbox(e.Context, broker).PublicarPendientesAsync(10);
        var herramienta = new HerramientaDemo(e.Context, broker, NullLogger<HerramientaDemo>.Instance);

        var resultado = await herramienta.EjecutarAsync(ComandoWorker.Interpretar(["--publicar-duplicado"]));

        resultado.CodigoSalida.Should().Be(0, resultado.Mensaje);
        broker.Publicados.Should().HaveCount(2);
        broker.Publicados[1].MessageId.Should().Be(broker.Publicados[0].MessageId);
        broker.Publicados[1].Cuerpo.ToArray().Should().Equal(broker.Publicados[0].Cuerpo.ToArray());

        var manejador = ArmadoMensajeria.Manejador(ArmadoMensajeria.Procesador(e.Context, new CorreosEnMemoria()), broker);
        (await broker.EntregarSiguienteAsync(manejador))!.Duplicado.Should().BeFalse();
        (await broker.EntregarSiguienteAsync(manejador))!.Duplicado.Should().BeTrue();
        (await e.Context.NotificacionesVenta.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task TC102_PublicarDuplicado_SinEventosPublicadosOConIdDesconocido_TerminaConError()
    {
        await using var context = TestDbContextFactory.Create();
        var broker = new BrokerEnMemoria();
        var herramienta = new HerramientaDemo(context, broker, NullLogger<HerramientaDemo>.Instance);

        (await herramienta.PublicarDuplicadoAsync(null)).CodigoSalida.Should().Be(1);
        (await herramienta.PublicarDuplicadoAsync(Guid.NewGuid())).Mensaje.Should().Contain("no está en el outbox");
        broker.Intentos.Should().Be(0);
    }

    [Fact]
    public async Task TC103_PublicarPoison_ElWorkerLoMandaALaDlq()
    {
        await using var context = TestDbContextFactory.Create();
        var broker = new BrokerEnMemoria();

        var resultado = await new HerramientaDemo(context, broker, NullLogger<HerramientaDemo>.Instance).PublicarPoisonAsync();
        var procesado = await broker.EntregarSiguienteAsync(ArmadoMensajeria.Manejador(ArmadoMensajeria.Procesador(context, new CorreosEnMemoria()), broker));

        resultado.CodigoSalida.Should().Be(0);
        procesado!.Decision.Should().Be(DecisionMensaje.EnviarADlq);
        broker.Cola(Topologia.ColaDlq).Single().MessageId.Should().Be(resultado.MessageId);
    }

    [Fact]
    public async Task TC104_EscritorDeCorreos_NoSeSaleDeSuCarpetaYSobrescribeElMismoArchivo()
    {
        var carpeta = Path.Combine(Path.GetTempPath(), "novatech-correos-" + Guid.NewGuid().ToString("N"));
        try
        {
            var escritor = new EscritorCorreosEml(carpeta);

            var nombre = await escritor.GuardarAsync(Path.Combine("..", "..", "fuera.eml"), "uno");
            await escritor.GuardarAsync("fuera.eml", "dos");

            nombre.Should().Be("fuera.eml");
            Directory.GetFiles(carpeta).Should().ContainSingle().Which.Should().EndWith("fuera.eml");
            (await File.ReadAllTextAsync(Path.Combine(carpeta, "fuera.eml"))).Should().Be("dos", "un reintento sobrescribe y no duplica");
        }
        finally
        {
            if (Directory.Exists(carpeta)) Directory.Delete(carpeta, recursive: true);
        }
    }

    [Fact]
    public void TC105_CorreoEml_EscapaElHtmlYNoPermiteInyectarEncabezados()
    {
        var datos = new DatosCorreoVenta(Guid.NewGuid(), "V-00000001", "F-00000001", "E310000000001", new DateTime(2026, 11, 21, 18, 0, 0, DateTimeKind.Utc),
            "<script>alert(1)</script>", "130000001", "cliente@test.com\r\nBcc: espia@test.com", "Efectivo",
            [new LineaCorreo("A-1", "Cable <b>UTP</b>", 2, 100m, 0m, 200m)], 200m, 0m, 36m, 236m);

        var eml = ConstructorCorreoVenta.Construir(datos, "NovaTech <facturacion@novatech.com.do>");
        var encabezados = eml[..eml.IndexOf("\r\n\r\n", StringComparison.Ordinal)];

        encabezados.Split("\r\n").Should().NotContain(l => l.StartsWith("Bcc:"), "un salto de línea en el correo no crea encabezados nuevos");
        encabezados.Should().Contain("Subject: =?utf-8?B?", "el asunto con tildes va codificado (RFC 2047)");
        eml.Should().NotContain("<script>").And.Contain("&lt;script&gt;").And.Contain("Cable &lt;b&gt;UTP&lt;/b&gt;");
        eml.Should().Contain("21/11/2026 14:00", "la fecha se muestra en hora dominicana (UTC-4)");
        eml.Should().Contain("RD$ 236.00");
        ConstructorCorreoVenta.NombreArchivo(datos).Should().Be($"20261121-F-00000001-{datos.EventoId:N}.eml");
    }
}
