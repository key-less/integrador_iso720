using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NovaTech.Domain.Enums;
using NovaTech.Mensajeria;
using NovaTech.Tests.Helpers;
using NovaTech.Worker;
using NovaTech.Worker.Procesamiento;

namespace NovaTech.Tests.Mensajeria;

/// <summary>
/// Consumidor: idempotencia, acciones en una sola transacción, ACK después del commit, reintentos con la cola
/// .reintento y DLQ. Todo sobre SQLite y el broker en memoria, sin Docker.
/// </summary>
public class ConsumidorTests
{
    /// <summary>Una venta facturada de verdad (con su outbox) y el mensaje tal como lo publicaría la Web.</summary>
    private static async Task<(EscenarioFacturacion E, BrokerEnMemoria Broker, CorreosEnMemoria Correos)> VentaPublicadaAsync()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2), (e.B, 1));
        (await ArmadoMensajeria.EmisionConOutbox(e).EmitirAsync(ventaId)).Exito.Should().BeTrue();
        e.Context.ChangeTracker.Clear();

        var broker = new BrokerEnMemoria();
        (await ArmadoMensajeria.Outbox(e.Context, broker).PublicarPendientesAsync(10)).Publicados.Should().Be(1);
        e.Context.ChangeTracker.Clear();
        return (e, broker, new CorreosEnMemoria());
    }

    [Fact]
    public async Task TC82_EventoValido_HaceLasTresAccionesYConfirma()
    {
        var (e, broker, correos) = await VentaPublicadaAsync();
        var manejador = ArmadoMensajeria.Manejador(ArmadoMensajeria.Procesador(e.Context, correos), broker);

        var resultado = await broker.EntregarSiguienteAsync(manejador);

        resultado!.Decision.Should().Be(DecisionMensaje.Ack);
        e.Context.ChangeTracker.Clear();
        var factura = await e.Context.Facturas.AsNoTracking().Include(f => f.Venta).SingleAsync();
        var procesado = await e.Context.MensajesProcesados.AsNoTracking().SingleAsync();
        procesado.Consumidor.Should().Be("NovaTech.Worker.Auditoria");

        var auditoria = await e.Context.RegistrosAuditoria.AsNoTracking().SingleAsync(a => a.Accion == "VentaRealizadaRecibida");
        auditoria.EntidadId.Should().Be(factura.Venta.NumeroVenta);
        auditoria.Detalle.Should().Contain(factura.NumeroFactura).And.NotContain("ATENCIÓN");

        var resumen = await e.Context.ResumenesVentasDiarios.AsNoTracking().SingleAsync();
        resumen.Cantidad.Should().Be(1);
        resumen.Total.Should().Be(factura.MontoTotal).And.Be(295m, "(2 x 100 + 50) + 18 % de ITBIS");
        resumen.Fecha.Should().Be(NovaTech.Application.Services.HoraDominicana.Hoy(factura.FechaEmision));

        var notificacion = await e.Context.NotificacionesVenta.AsNoTracking().SingleAsync();
        notificacion.ClienteEmail.Should().Be("e@test.com");
        notificacion.Asunto.Should().Contain(factura.NumeroFactura);
        notificacion.EventoId.Should().Be(procesado.EventoId);
        var eml = correos.Archivos[notificacion.RutaArchivo];
        eml.Should().Contain("To: e@test.com").And.Contain("Content-Type: text/html; charset=utf-8");
        eml.Should().Contain(factura.NCF).And.Contain("Producto A").And.Contain("Producto B").And.Contain("295.00");
        broker.Cola(Topologia.ColaDlq).Should().BeEmpty();
    }

    [Fact]
    public async Task TC83_Duplicado_SeProcesaUnaSolaVezYSeConfirmaConLog()
    {
        var (e, broker, correos) = await VentaPublicadaAsync();
        var original = broker.Cola(Topologia.ColaAuditoria).Single();
        await broker.PublicarAsync(new MensajeAPublicar(Topologia.ExchangeVentas, Topologia.ClaveVentaRealizada,
            original.MessageId!, "VentaRealizada", original.Cuerpo));
        var logger = new ListLogger<ProcesadorVentaRealizada>();
        var manejador = ArmadoMensajeria.Manejador(ArmadoMensajeria.Procesador(e.Context, correos, logger: logger), broker);

        var primera = await broker.EntregarSiguienteAsync(manejador);
        var segunda = await broker.EntregarSiguienteAsync(manejador);

        primera!.Duplicado.Should().BeFalse();
        segunda!.Decision.Should().Be(DecisionMensaje.Ack, "un duplicado se confirma: reintentarlo no tiene sentido");
        segunda.Duplicado.Should().BeTrue();
        logger.Entries.Should().Contain(l => l.Message.Contains("duplicado ignorado"));
        (await e.Context.MensajesProcesados.CountAsync()).Should().Be(1);
        (await e.Context.NotificacionesVenta.CountAsync()).Should().Be(1);
        (await e.Context.RegistrosAuditoria.CountAsync(a => a.Accion == "VentaRealizadaRecibida")).Should().Be(1);
        (await e.Context.ResumenesVentasDiarios.SingleAsync()).Cantidad.Should().Be(1, "el resumen no cuenta dos veces la misma venta");
        correos.Llamadas.Should().Be(1);
    }

    [Theory]
    [InlineData("{\"eventoId\":")]
    [InlineData("esto no es json")]
    [InlineData("[1,2,3]")]
    [InlineData("{\"tipo\":\"VentaRealizada\",\"eventoId\":\"6f1c2f0e-3a0b-4c55-9d43-2f6f0d0b9a11\",\"clienteId\":7,\"fecha\":\"2026-11-21T14:03:00Z\",\"total\":10}")]
    [InlineData("{\"tipo\":\"VentaRealizada\",\"eventoId\":\"6f1c2f0e-3a0b-4c55-9d43-2f6f0d0b9a11\",\"ventaId\":\"cuarenta\",\"clienteId\":7,\"fecha\":\"2026-11-21T14:03:00Z\",\"total\":10}")]
    [InlineData("{\"tipo\":\"PagoRegistrado\",\"eventoId\":\"6f1c2f0e-3a0b-4c55-9d43-2f6f0d0b9a11\",\"ventaId\":1,\"clienteId\":7,\"fecha\":\"2026-11-21T14:03:00Z\",\"total\":10}")]
    public async Task TC84_Poison_VaDirectoALaDlqSinReintentosNiEscrituras(string cuerpo)
    {
        await using var context = TestDbContextFactory.Create();
        var broker = new BrokerEnMemoria();
        await broker.PublicarAsync(new MensajeAPublicar(Topologia.ExchangeVentas, Topologia.ClaveVentaRealizada, Guid.NewGuid().ToString(),
            "VentaRealizada", Encoding.UTF8.GetBytes(cuerpo)));
        var manejador = ArmadoMensajeria.Manejador(ArmadoMensajeria.Procesador(context, new CorreosEnMemoria()), broker);

        var resultado = await broker.EntregarSiguienteAsync(manejador);

        resultado!.Decision.Should().Be(DecisionMensaje.EnviarADlq);
        resultado.Intento.Should().Be(0, "un poison no consume reintentos");
        broker.Cola(Topologia.ColaDlq).Should().ContainSingle();
        broker.Cola(Topologia.ColaReintento).Should().BeEmpty();
        (await context.MensajesProcesados.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task TC85_EventoDeUnaVentaInexistente_EsPermanenteYVaALaDlq()
    {
        var (e, broker, correos) = await VentaPublicadaAsync();
        await e.Context.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys = OFF;");
        await e.Context.ComprobantesElectronicos.ExecuteDeleteAsync();
        await e.Context.Facturas.ExecuteDeleteAsync();
        var manejador = ArmadoMensajeria.Manejador(ArmadoMensajeria.Procesador(e.Context, correos), broker);

        var resultado = await broker.EntregarSiguienteAsync(manejador);

        resultado!.Decision.Should().Be(DecisionMensaje.EnviarADlq);
        resultado.Detalle.Should().Contain("no existe o no está facturada");
        (await e.Context.MensajesProcesados.CountAsync()).Should().Be(0, "la marca de idempotencia se revierte con la transacción");
    }

    [Fact]
    public async Task TC86_ErrorTransitorio_PasaPorLaColaDeReintentoYTrasTresReintentosTerminaEnLaDlq()
    {
        var (e, broker, correos) = await VentaPublicadaAsync();
        correos.Fallo = new IOException("Disco no disponible.");
        var manejador = ArmadoMensajeria.Manejador(ArmadoMensajeria.Procesador(e.Context, correos), broker);
        var intentos = new List<int>();

        for (var vuelta = 0; vuelta < 10 && broker.Cola(Topologia.ColaAuditoria).Count > 0; vuelta++)
        {
            var resultado = await broker.EntregarSiguienteAsync(manejador);
            intentos.Add(resultado!.Intento);
            if (resultado.Decision == DecisionMensaje.Reintentar)
            {
                broker.Cola(Topologia.ColaReintento).Should().ContainSingle("el mensaje espera el TTL en la cola de reintento");
                Encabezados.LeerIntento(broker.Cola(Topologia.ColaReintento).Single().Encabezados).Should().Be(resultado.Intento + 1);
                broker.ExpirarReintentos();
            }
        }

        intentos.Should().Equal([0, 1, 2, 3], "la entrega original y tres reintentos");
        broker.Cola(Topologia.ColaDlq).Should().ContainSingle();
        var muerto = broker.Cola(Topologia.ColaDlq).Single();
        Encabezados.LeerIntento(muerto.Encabezados).Should().Be(3);
        muerto.MessageId.Should().Be(broker.Publicados[0].MessageId, "el MessageId se conserva en cada vuelta");
        e.Context.ChangeTracker.Clear();
        (await e.Context.MensajesProcesados.CountAsync()).Should().Be(0);
        (await e.Context.NotificacionesVenta.CountAsync()).Should().Be(0);
        (await e.Context.ResumenesVentasDiarios.CountAsync()).Should().Be(0, "nada queda a medias");
    }

    [Fact]
    public async Task TC87_ErrorTransitorioQueSeRecupera_SeProcesaEnElReintentoUnaSolaVez()
    {
        var (e, broker, correos) = await VentaPublicadaAsync();
        correos.Fallo = new IOException("Disco no disponible.");
        var manejador = ArmadoMensajeria.Manejador(ArmadoMensajeria.Procesador(e.Context, correos), broker);

        (await broker.EntregarSiguienteAsync(manejador))!.Decision.Should().Be(DecisionMensaje.Reintentar);
        correos.Fallo = null;
        broker.ExpirarReintentos();
        var segunda = await broker.EntregarSiguienteAsync(manejador);

        segunda!.Decision.Should().Be(DecisionMensaje.Ack);
        segunda.Intento.Should().Be(1);
        e.Context.ChangeTracker.Clear();
        (await e.Context.MensajesProcesados.CountAsync()).Should().Be(1);
        (await e.Context.NotificacionesVenta.CountAsync()).Should().Be(1);
        broker.Cola(Topologia.ColaDlq).Should().BeEmpty();
    }

    [Fact]
    public async Task TC88_ElAckOcurreDespuesDelCommit()
    {
        var (e, broker, correos) = await VentaPublicadaAsync();
        var entrega = broker.Cola(Topologia.ColaAuditoria).Single();
        var manejador = ArmadoMensajeria.Manejador(ArmadoMensajeria.Procesador(e.Context, correos), broker);
        bool? sinTransaccion = null;
        int? procesadosAlConfirmar = null;
        var canal = new CanalEntregaSimulado
        {
            AlHacerAck = () =>
            {
                sinTransaccion = e.Context.Database.CurrentTransaction is null;
                procesadosAlConfirmar = e.Context.MensajesProcesados.Count();
            }
        };

        await manejador.ManejarAsync(entrega, canal);

        canal.Eventos.Should().Equal("ack");
        sinTransaccion.Should().BeTrue("la transacción ya se confirmó cuando se hace el Ack");
        procesadosAlConfirmar.Should().Be(1);
    }

    [Fact]
    public async Task TC89_SiElProcesamientoFalla_NoHayAckSinAntesDejarLaCopiaEnReintento()
    {
        var (e, broker, correos) = await VentaPublicadaAsync();
        correos.Fallo = new IOException("Disco no disponible.");
        var entrega = broker.Cola(Topologia.ColaAuditoria).Single();
        var copiasAntesDelAck = -1;
        var canal = new CanalEntregaSimulado { AlHacerAck = () => copiasAntesDelAck = broker.Cola(Topologia.ColaReintento).Count };

        await ArmadoMensajeria.Manejador(ArmadoMensajeria.Procesador(e.Context, correos), broker).ManejarAsync(entrega, canal);

        canal.Eventos.Should().Equal("ack");
        copiasAntesDelAck.Should().Be(1, "primero se publica la copia con confirmación y después se confirma el original");
    }

    [Fact]
    public async Task TC90_SiNoSePuedePublicarElReintento_SeReencolaElOriginalEnVezDePerderlo()
    {
        var (e, broker, correos) = await VentaPublicadaAsync();
        correos.Fallo = new IOException("Disco no disponible.");
        var entrega = broker.Cola(Topologia.ColaAuditoria).Single();
        var reintentosCaidos = new BrokerEnMemoria { Fallo = new TimeoutException("Sin confirmación.") };
        var canal = new CanalEntregaSimulado();

        await ArmadoMensajeria.Manejador(ArmadoMensajeria.Procesador(e.Context, correos), reintentosCaidos).ManejarAsync(entrega, canal);

        canal.Eventos.Should().Equal("nack-reencolar");
    }

    [Theory]
    [InlineData(ModoSimulacionFallo.Transitorio, DecisionMensaje.Reintentar)]
    [InlineData(ModoSimulacionFallo.Poison, DecisionMensaje.EnviarADlq)]
    [InlineData(ModoSimulacionFallo.Ninguno, DecisionMensaje.Ack)]
    public async Task TC91_SimularFallo_FuerzaElEscenarioDeLaDemo(ModoSimulacionFallo modo, DecisionMensaje esperada)
    {
        var (e, broker, correos) = await VentaPublicadaAsync();
        var manejador = ArmadoMensajeria.Manejador(ArmadoMensajeria.Procesador(e.Context, correos, modo), broker);

        (await broker.EntregarSiguienteAsync(manejador))!.Decision.Should().Be(esperada);
    }

    [Theory]
    [InlineData("transitorio", ModoSimulacionFallo.Transitorio)]
    [InlineData("POISON", ModoSimulacionFallo.Poison)]
    [InlineData("ninguno", ModoSimulacionFallo.Ninguno)]
    public void TC92_SimularFallo_SeLeeDeLaConfiguracionSinDistinguirMayusculas(string valor, ModoSimulacionFallo esperado)
    {
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Worker:SimularFallo"] = valor,
            ["ConnectionStrings:DefaultConnection"] = "Server=(localdb)\\unused;Database=X;Trusted_Connection=True"
        }).Build();

        using var servicios = new ServiceCollection().AddLogging().AgregarWorkerNovaTech(configuracion, Path.GetTempPath()).BuildServiceProvider();

        servicios.GetRequiredService<IOptions<WorkerOptions>>().Value.SimularFallo.Should().Be(esperado);
        using var scope = servicios.CreateScope();
        scope.ServiceProvider.GetRequiredService<ProcesadorVentaRealizada>().Should().NotBeNull("el contenedor del Worker resuelve el procesador");
    }

    [Theory]
    [InlineData(typeof(NovaTech.Mensajeria.EventoInvalidoException), 0, DecisionMensaje.EnviarADlq)]
    [InlineData(typeof(System.Text.Json.JsonException), 2, DecisionMensaje.EnviarADlq)]
    [InlineData(typeof(TimeoutException), 0, DecisionMensaje.Reintentar)]
    [InlineData(typeof(TimeoutException), 2, DecisionMensaje.Reintentar)]
    [InlineData(typeof(TimeoutException), 3, DecisionMensaje.EnviarADlq)]
    [InlineData(typeof(IOException), 1, DecisionMensaje.Reintentar)]
    [InlineData(typeof(DbUpdateException), 0, DecisionMensaje.Reintentar)]
    [InlineData(typeof(InvalidOperationException), 0, DecisionMensaje.Reintentar)]
    [InlineData(typeof(InvalidOperationException), 5, DecisionMensaje.EnviarADlq)]
    public void TC93_PoliticaReintentos_ClasificaPorTipoDeErrorYNumeroDeIntento(Type tipo, int intento, DecisionMensaje esperada)
    {
        var error = tipo == typeof(NovaTech.Mensajeria.EventoInvalidoException)
            ? new NovaTech.Mensajeria.EventoInvalidoException("x")
            : (Exception)Activator.CreateInstance(tipo, "x")!;

        PoliticaReintentos.Decidir(error, intento).Should().Be(esperada);
    }

    [Fact]
    public void TC94_PoliticaReintentos_UnEventoYaProcesadoSeConfirma()
    {
        PoliticaReintentos.Decidir(new EventoYaProcesadoException(Guid.NewGuid()), 0).Should().Be(DecisionMensaje.Ack);
        PoliticaReintentos.MaximoReintentos.Should().Be(3);
    }

    [Fact]
    public async Task TC95_DosVentasDelMismoDia_AcumulanEnUnSoloResumen()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var emision = ArmadoMensajeria.EmisionConOutbox(e);
        (await emision.EmitirAsync(await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1)))).Exito.Should().BeTrue();
        (await emision.EmitirAsync(await e.GuardarPrefacturaAsync(e.Consumidor, MetodoPago.Tarjeta, (e.B, 1)))).Exito.Should().BeTrue();
        e.Context.ChangeTracker.Clear();
        var broker = new BrokerEnMemoria();
        await ArmadoMensajeria.Outbox(e.Context, broker).PublicarPendientesAsync(10);
        var manejador = ArmadoMensajeria.Manejador(ArmadoMensajeria.Procesador(e.Context, new CorreosEnMemoria()), broker);

        await broker.EntregarSiguienteAsync(manejador);
        await broker.EntregarSiguienteAsync(manejador);

        var resumen = await e.Context.ResumenesVentasDiarios.AsNoTracking().SingleAsync();
        resumen.Cantidad.Should().Be(2);
        resumen.Total.Should().Be(118m + 59m);
        (await e.Context.NotificacionesVenta.CountAsync()).Should().Be(2);
    }

    /// <summary>
    /// Revisión adversarial: un campo obligatorio del evento que falta en el JSON llegaba con su valor por defecto.
    /// Para <c>total</c> el 0 es un valor posible, así que el mensaje se aceptaba: se confirmaba, sumaba una venta de
    /// RD$ 0.00 al resumen diario y enviaba el correo. Un mensaje al que le faltan campos es poison y va a la DLQ.
    /// </summary>
    [Theory]
    [InlineData("total")]
    [InlineData("fecha")]
    [InlineData("ventaId")]
    [InlineData("clienteId")]
    [InlineData("eventoId")]
    public async Task TC119_EventoSinUnCampoObligatorio_EsPoisonYNoTocaElResumen(string campo)
    {
        var (e, broker, correos) = await VentaPublicadaAsync();
        var original = broker.Cola(Topologia.ColaAuditoria).Single();
        var json = System.Text.Json.Nodes.JsonNode.Parse(original.Cuerpo.Span)!.AsObject();
        json.Remove(campo).Should().BeTrue($"el evento publicado por la Web trae {campo}");
        var incompleto = new MensajeEntrante(Encoding.UTF8.GetBytes(json.ToJsonString()), original.MessageId, original.Tipo, original.Encabezados);
        var canal = new CanalEntregaSimulado();

        var resultado = await ArmadoMensajeria.Manejador(ArmadoMensajeria.Procesador(e.Context, correos), broker).ManejarAsync(incompleto, canal);

        resultado.Decision.Should().Be(DecisionMensaje.EnviarADlq);
        resultado.Detalle.Should().Contain(campo);
        canal.Eventos.Should().Equal("nack-dlq");
        e.Context.ChangeTracker.Clear();
        (await e.Context.ResumenesVentasDiarios.CountAsync()).Should().Be(0);
        (await e.Context.MensajesProcesados.CountAsync()).Should().Be(0);
        correos.Llamadas.Should().Be(0);
    }
}
