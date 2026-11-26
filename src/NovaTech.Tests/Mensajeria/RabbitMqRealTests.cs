using System.Net.Sockets;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NovaTech.Domain.Enums;
using NovaTech.Infrastructure.Data;
using NovaTech.Mensajeria;
using NovaTech.Mensajeria.RabbitMq;
using NovaTech.Tests.Facturacion;
using NovaTech.Tests.Helpers;
using NovaTech.Worker;
using NovaTech.Worker.Consumo;
using NovaTech.Worker.Herramientas;
using NovaTech.Worker.Procesamiento;
using RabbitMQ.Client;

namespace NovaTech.Tests.Mensajeria;

/// <summary>
/// <c>[Fact]</c> que se salta sola si no hay un broker escuchando en el loopback IPv4 <c>127.0.0.1:5672</c> (docker compose up -d).
/// Evita que el build falle en una máquina sin Docker; la prueba corre cuando el broker está arriba.
/// </summary>
public sealed class FactRabbitMqAttribute : FactAttribute
{
    // Docker publica el puerto de loopback IPv4. Usar localhost puede resolver primero a ::1 en Windows,
    // donde no existe un listener IPv6, y marcar falsamente el broker como ausente.
    public const string Host = "127.0.0.1";
    public const int Puerto = 5672;

    public static readonly bool BrokerDisponible = HayBroker();

    public FactRabbitMqAttribute()
    {
        if (!BrokerDisponible) Skip = $"No hay un broker RabbitMQ en {Host}:{Puerto}. Levántelo con 'docker compose up -d' en la raíz.";
    }

    private static bool HayBroker()
    {
        try
        {
            using var cliente = new TcpClient();
            return cliente.ConnectAsync(Host, Puerto).Wait(TimeSpan.FromSeconds(1)) && cliente.Connected;
        }
        catch (Exception)
        {
            return false;
        }
    }
}

/// <summary>
/// Pruebas contra RabbitMQ real (<c>docker compose up -d</c>, usuario novatech/novatech). Verifican lo que el
/// broker en memoria no puede: la topología con DLX y TTL declarada de verdad, los publisher confirms, el
/// mensaje no enrutable devuelto y el recorrido completo outbox → broker → consumidor.
/// Usan las colas reales de la aplicación (las vacían al empezar): no se corren con un Worker consumiendo.
/// Las pruebas de una misma clase no corren en paralelo, así que no se pisan entre sí.
/// </summary>
[Trait("Categoria", "RabbitMQ")]
public class RabbitMqRealTests : IAsyncLifetime
{
    private static readonly RabbitMqOptions Opciones = new()
    {
        Host = FactRabbitMqAttribute.Host,
        Puerto = FactRabbitMqAttribute.Puerto,
        Usuario = "novatech",
        Clave = "novatech",
        TiempoConfirmacionSegundos = 10
    };

    private ConexionRabbitMq? _conexion;
    private IChannel? _canal;

    public async Task InitializeAsync()
    {
        // Sin broker las pruebas están saltadas: no hay nada que preparar.
        if (!FactRabbitMqAttribute.BrokerDisponible) return;

        _conexion = new ConexionRabbitMq(Opciones, "NovaTech.Tests");
        var conexion = await _conexion.ObtenerAsync();
        _canal = await conexion.CreateChannelAsync();
        await TopologiaRabbitMq.DeclararAsync(_canal);
        foreach (var cola in new[] { Topologia.ColaAuditoria, Topologia.ColaReintento, Topologia.ColaDlq, Topologia.ColaRecibos, Topologia.ColaRecibosReintento, Topologia.ColaRecibosDlq })
        {
            await _canal.QueuePurgeAsync(cola);
        }
    }

    public async Task DisposeAsync()
    {
        if (_canal is not null) await _canal.DisposeAsync();
        if (_conexion is not null) await _conexion.DisposeAsync();
    }

    private async Task<uint> ContarAsync(string cola) => (await _canal!.QueueDeclarePassiveAsync(cola)).MessageCount;

    private static async Task<bool> EsperarAsync(Func<Task<bool>> condicion, TimeSpan limite)
    {
        var fin = DateTime.UtcNow + limite;
        while (DateTime.UtcNow < fin)
        {
            try
            {
                if (await condicion()) return true;
            }
            catch (Exception)
            {
                // La base compartida del escenario puede estar en medio de la transacción del consumidor: se reintenta.
            }
            await Task.Delay(100);
        }
        return false;
    }

    private static MensajeAPublicar Mensaje(string exchange, string clave, Guid? id = null, IReadOnlyDictionary<string, object?>? encabezados = null) =>
        new(exchange, clave, (id ?? Guid.NewGuid()).ToString(), "VentaRealizada", Encoding.UTF8.GetBytes("{}"), encabezados);

    [FactRabbitMq]
    public async Task TC114_Broker_LaTopologiaSeDeclaraConDlxYTtl_YUnNackSinRequeueTerminaEnLaDlq()
    {
        // Declarar otra vez no falla: la topología es idempotente y la declaran los dos lados.
        await TopologiaRabbitMq.DeclararAsync(_canal!);
        await using var publicador = new PublicadorRabbitMq(_conexion!, Opciones);

        await publicador.PublicarAsync(Mensaje(Topologia.ExchangeVentas, Topologia.ClaveVentaRealizada));

        (await EsperarAsync(async () => await ContarAsync(Topologia.ColaAuditoria) == 1, TimeSpan.FromSeconds(5))).Should().BeTrue();
        var entrega = await _canal!.BasicGetAsync(Topologia.ColaAuditoria, autoAck: false);
        entrega.Should().NotBeNull();
        entrega!.BasicProperties.DeliveryMode.Should().Be(DeliveryModes.Persistent);
        entrega.BasicProperties.ContentType.Should().Be("application/json");
        await _canal.BasicNackAsync(entrega.DeliveryTag, multiple: false, requeue: false);

        (await EsperarAsync(async () => await ContarAsync(Topologia.ColaDlq) == 1, TimeSpan.FromSeconds(5)))
            .Should().BeTrue("el Nack sin requeue manda el mensaje a la DLQ por el dead-letter exchange");
        (await ContarAsync(Topologia.ColaAuditoria)).Should().Be(0u);
    }

    [FactRabbitMq]
    public async Task TC115_Broker_UnMensajeNoEnrutableFallaEnVezDeConfirmarseYPerderse()
    {
        await using var publicador = new PublicadorRabbitMq(_conexion!, Opciones);

        var intento = () => publicador.PublicarAsync(Mensaje(Topologia.ExchangeVentas, "clave.sin.cola"));

        await intento.Should().ThrowAsync<Exception>("mandatory: true devuelve el mensaje sin cola de destino");
    }

    [FactRabbitMq]
    public async Task TC116_Broker_LaColaDeReintentoDevuelveElMensajeALaPrincipalTrasElTtl()
    {
        await using var publicador = new PublicadorRabbitMq(_conexion!, Opciones);
        await publicador.PublicarAsync(Mensaje(Topologia.ExchangePorDefecto, Topologia.ColaReintento,
            encabezados: new Dictionary<string, object?> { [Encabezados.Intento] = 1 }));

        (await ContarAsync(Topologia.ColaReintento)).Should().Be(1u);
        (await EsperarAsync(async () => await ContarAsync(Topologia.ColaAuditoria) == 1, TimeSpan.FromSeconds(15)))
            .Should().BeTrue("tras el TTL de 5 s el mensaje vuelve a la cola principal");

        (await ContarAsync(Topologia.ColaReintento)).Should().Be(0u);
        var entrega = await _canal!.BasicGetAsync(Topologia.ColaAuditoria, autoAck: true);
        Encabezados.LeerIntento(new Dictionary<string, object?>(entrega!.BasicProperties.Headers!)).Should().Be(1, "x-intento sobrevive al recorrido");
    }

    [FactRabbitMq]
    public async Task TC117_Broker_RecorridoCompleto_OutboxConsumidorDuplicadoYPoison()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2), (e.B, 1));
        (await ArmadoMensajeria.EmisionConOutbox(e).EmitirAsync(ventaId)).Exito.Should().BeTrue();
        e.Context.ChangeTracker.Clear();

        await using var publicador = new PublicadorRabbitMq(_conexion!, Opciones);
        (await ArmadoMensajeria.Outbox(e.Context, publicador).PublicarPendientesAsync(10)).Publicados.Should().Be(1, "el broker confirmó la publicación");
        e.Context.ChangeTracker.Clear();

        var correos = new CorreosEnMemoria();
        await using var consumidor = IniciarConsumidor(e.Context, correos, ModoSimulacionFallo.Ninguno, out var host);
        await host.StartAsync(CancellationToken.None);
        try
        {
            (await EsperarAsync(async () => await e.Context.NotificacionesVenta.CountAsync() == 1, TimeSpan.FromSeconds(15)))
                .Should().BeTrue("el consumidor procesa el evento publicado por el outbox");
            await Task.Delay(1500); // deja que el consumidor termine el commit y el ACK (comparten la conexión SQLite del escenario)
            correos.Archivos.Should().HaveCount(1);

            // Duplicado: mismo MessageId, mismo cuerpo. No se repite la acción.
            var herramienta = new HerramientaDemo(e.Context, publicador, NullLogger<HerramientaDemo>.Instance);
            (await herramienta.PublicarDuplicadoAsync(null)).CodigoSalida.Should().Be(0);
            await Task.Delay(2000);
            (await ContarAsync(Topologia.ColaAuditoria)).Should().Be(0u);
            (await e.Context.NotificacionesVenta.CountAsync()).Should().Be(1, "el duplicado se confirma sin repetir la acción");
            (await e.Context.MensajesProcesados.CountAsync()).Should().Be(1);
            (await e.Context.ResumenesVentasDiarios.SingleAsync()).Cantidad.Should().Be(1);

            // Poison: va a la DLQ sin reintentos.
            (await herramienta.PublicarPoisonAsync()).CodigoSalida.Should().Be(0);
            (await EsperarAsync(async () => await ContarAsync(Topologia.ColaDlq) == 1, TimeSpan.FromSeconds(10)))
                .Should().BeTrue("el mensaje corrupto termina en la DLQ");
            (await ContarAsync(Topologia.ColaReintento)).Should().Be(0u, "un poison no se reintenta");
        }
        finally
        {
            await host.StopAsync(CancellationToken.None);
        }
    }

    [FactRabbitMq]
    public async Task TC118_Broker_ErrorTransitorioPersistente_PasaPorLaColaDeReintentoTresVecesYTerminaEnLaDlq()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));
        (await ArmadoMensajeria.EmisionConOutbox(e).EmitirAsync(ventaId)).Exito.Should().BeTrue();
        e.Context.ChangeTracker.Clear();
        await using var publicador = new PublicadorRabbitMq(_conexion!, Opciones);
        await ArmadoMensajeria.Outbox(e.Context, publicador).PublicarPendientesAsync(10);
        e.Context.ChangeTracker.Clear();

        await using var consumidor = IniciarConsumidor(e.Context, new CorreosEnMemoria(), ModoSimulacionFallo.Transitorio, out var host);
        await host.StartAsync(CancellationToken.None);
        try
        {
            // 3 reintentos x TTL de 5 s = unos 15 s antes de la DLQ.
            (await EsperarAsync(async () => await ContarAsync(Topologia.ColaDlq) == 1, TimeSpan.FromSeconds(40)))
                .Should().BeTrue("con 3 reintentos agotados el mensaje va a la DLQ");
            var muerto = await _canal!.BasicGetAsync(Topologia.ColaDlq, autoAck: true);
            Encabezados.LeerIntento(new Dictionary<string, object?>(muerto!.BasicProperties.Headers!)).Should().Be(PoliticaReintentos.MaximoReintentos);
            (await ContarAsync(Topologia.ColaAuditoria)).Should().Be(0u);
            (await ContarAsync(Topologia.ColaReintento)).Should().Be(0u);
            (await e.Context.MensajesProcesados.CountAsync()).Should().Be(0, "ningún intento llegó a confirmar la transacción");
        }
        finally
        {
            await host.StopAsync(CancellationToken.None);
        }
    }

    /// <summary>
    /// Revisión adversarial: <see cref="Topologia"/> indica borrar la cola en la consola si cambian sus argumentos.
    /// Al borrarla, el broker cancela el consumidor (basic.cancel) pero el canal sigue abierto: el Worker se quedaba
    /// esperando para siempre sin consumir, aunque la Web volviera a declarar la cola y publicara en ella.
    /// </summary>
    [FactRabbitMq]
    public async Task TC120_Broker_SiSeBorraLaColaPrincipal_ElConsumidorVuelveASuscribirseYProcesa()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));
        (await ArmadoMensajeria.EmisionConOutbox(e).EmitirAsync(ventaId)).Exito.Should().BeTrue();
        e.Context.ChangeTracker.Clear();

        var correos = new CorreosEnMemoria();
        await using var consumidor = IniciarConsumidor(e.Context, correos, ModoSimulacionFallo.Ninguno, out var host);
        await host.StartAsync(CancellationToken.None);
        try
        {
            (await EsperarAsync(async () => (await _canal!.QueueDeclarePassiveAsync(Topologia.ColaAuditoria)).ConsumerCount == 1, TimeSpan.FromSeconds(10)))
                .Should().BeTrue("el consumidor se suscribe al arrancar");
            await _canal!.QueueDeleteAsync(Topologia.ColaAuditoria);

            // La Web, en su siguiente publicación, abre un canal nuevo y vuelve a declarar la topología.
            await using var publicador = new PublicadorRabbitMq(_conexion!, Opciones);
            (await ArmadoMensajeria.Outbox(e.Context, publicador).PublicarPendientesAsync(10)).Publicados.Should().Be(1);
            e.Context.ChangeTracker.Clear();

            (await EsperarAsync(async () => await e.Context.NotificacionesVenta.CountAsync() == 1, TimeSpan.FromSeconds(20)))
                .Should().BeTrue("el consumidor cancelado por el broker se vuelve a suscribir y procesa el evento");
        }
        finally
        {
            await host.StopAsync(CancellationToken.None);
        }
    }

    /// <summary>
    /// Revisión adversarial: si la copia a la cola de reintento falla siempre (la cola fue borrada y el mensaje vuelve
    /// por mandatory), el original se reencolaba de inmediato sin subir x-intento: un bucle sin fin que nunca llegaba
    /// a la DLQ. Ahora el consumidor rearma canales y topología, y el mensaje sigue su recorrido normal.
    /// </summary>
    [FactRabbitMq]
    public async Task TC121_Broker_SiFallaLaCopiaAReintento_ElConsumidorRearmaLaTopologiaYNoQuedaEnBucle()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));
        (await ArmadoMensajeria.EmisionConOutbox(e).EmitirAsync(ventaId)).Exito.Should().BeTrue();
        e.Context.ChangeTracker.Clear();

        await using var consumidor = IniciarConsumidor(e.Context, new CorreosEnMemoria(), ModoSimulacionFallo.Transitorio, out var host);
        await host.StartAsync(CancellationToken.None);
        try
        {
            (await EsperarAsync(async () => (await _canal!.QueueDeclarePassiveAsync(Topologia.ColaAuditoria)).ConsumerCount == 1, TimeSpan.FromSeconds(10)))
                .Should().BeTrue("el consumidor se suscribe al arrancar");
            await _canal!.QueueDeleteAsync(Topologia.ColaReintento);

            // Se publica en el canal de la prueba (que no vuelve a declarar la topología), igual que una Web cuyo
            // canal ya estaba abierto antes de que se borrara la cola.
            var fila = await e.Context.MensajesSalida.SingleAsync();
            await new PublicadorEnCanal(_canal!, TimeSpan.FromSeconds(10)).PublicarAsync(new MensajeAPublicar(
                Topologia.ExchangeVentas, fila.ClaveEnrutamiento, fila.EventoId.ToString(), fila.Tipo, Encoding.UTF8.GetBytes(fila.Contenido)));

            (await EsperarAsync(async () => await ContarAsync(Topologia.ColaDlq) == 1, TimeSpan.FromSeconds(45)))
                .Should().BeTrue("el error transitorio agota sus reintentos y termina en la DLQ en vez de rebotar para siempre");
            var muerto = await _canal!.BasicGetAsync(Topologia.ColaDlq, autoAck: true);
            Encabezados.LeerIntento(new Dictionary<string, object?>(muerto!.BasicProperties.Headers!)).Should().Be(PoliticaReintentos.MaximoReintentos);
        }
        finally
        {
            await host.StopAsync(CancellationToken.None);
        }
    }

    /// <summary>
    /// Paso 3 del contrato §6 contra el broker real: el cobro graba PagoRegistrado en el outbox, se publica con
    /// confirmación a <c>novatech.recibos.pagos</c> (no a la cola de ventas), el consumidor genera el recibo, un
    /// duplicado no repite nada y un mensaje roto va a la DLQ de recibos.
    /// </summary>
    [FactRabbitMq]
    public async Task TC203_Broker_PagoRegistrado_LlegaALaColaDeRecibos_ElWorkerGeneraElReciboYUnPoisonVaASuDlq()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 2));
        var cuentaId = await e.CuentaDeAsync(facturaId);
        (await ArmadoMensajeria.FacturacionConOutbox(e).RegistrarPagoAsync(new NovaTech.Application.DTOs.PagoCuentaViewModel
        {
            CuentaId = cuentaId,
            Monto = 100m,
            MetodoPago = MetodoPago.Efectivo,
            ClaveOperacion = Guid.NewGuid()
        })).Exito.Should().BeTrue();
        e.Context.ChangeTracker.Clear();
        await using var publicador = new PublicadorRabbitMq(_conexion!, Opciones);

        (await ArmadoMensajeria.Outbox(e.Context, publicador).PublicarPendientesAsync(10)).Publicados.Should().Be(1);
        e.Context.ChangeTracker.Clear();
        (await ContarAsync(Topologia.ColaAuditoria)).Should().Be(0u, "el cobro no va a la cola de ventas");
        (await ContarAsync(Topologia.ColaRecibos)).Should().Be(1u);

        var correos = new CorreosEnMemoria();
        await using var consumidor = IniciarConsumidor(e.Context, correos, ModoSimulacionFallo.Ninguno, out var host);
        await host.StartAsync(CancellationToken.None);
        try
        {
            (await EsperarAsync(async () => await e.Context.NotificacionesPago.CountAsync() == 1, TimeSpan.FromSeconds(15)))
                .Should().BeTrue("el consumidor procesa el evento de cobro");
            await Task.Delay(1500);
            correos.Archivos.Should().HaveCount(1);
            correos.Archivos.Values.Single().Should().Contain("REC-00000001").And.Contain("136.00");
            (await ContarAsync(Topologia.ColaRecibos)).Should().Be(0u, "el mensaje se confirmó después del commit");

            var herramienta = new HerramientaDemo(e.Context, publicador, NullLogger<HerramientaDemo>.Instance);
            (await herramienta.PublicarDuplicadoAsync(null)).CodigoSalida.Should().Be(0);
            await Task.Delay(2000);
            (await e.Context.NotificacionesPago.CountAsync()).Should().Be(1, "el duplicado se confirma sin repetir la acción");
            (await e.Context.MensajesProcesados.CountAsync()).Should().Be(1);

            await publicador.PublicarAsync(new MensajeAPublicar(Topologia.ExchangeVentas, Topologia.ClavePagoRegistrado,
                Guid.NewGuid().ToString(), "PagoRegistrado", Encoding.UTF8.GetBytes("{\"pagoId\":")));
            (await EsperarAsync(async () => await ContarAsync(Topologia.ColaRecibosDlq) == 1, TimeSpan.FromSeconds(10)))
                .Should().BeTrue("el mensaje corrupto termina en la DLQ de recibos");
            (await ContarAsync(Topologia.ColaRecibosReintento)).Should().Be(0u, "un poison no se reintenta");
            (await ContarAsync(Topologia.ColaDlq)).Should().Be(0u, "y no en la de ventas");
        }
        finally
        {
            await host.StopAsync(CancellationToken.None);
        }
    }

    /// <summary>
    /// Consumidor real (<see cref="ConsumidorVentasRabbitMq"/>, con su BasicQos y su ACK manual) sobre la misma
    /// base SQLite del escenario y los correos en memoria.
    /// </summary>
    private static IAsyncDisposable IniciarConsumidor(ApplicationDbContext baseEscenario, CorreosEnMemoria correos,
        ModoSimulacionFallo modo, out ConsumidorVentasRabbitMq host)
    {
        var opcionesDb = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(baseEscenario.Database.GetDbConnection()).Options;
        var servicios = new ServiceCollection()
            .AddLogging(b => b.SetMinimumLevel(LogLevel.Warning))
            .AddSingleton(Options.Create(new WorkerOptions { SimularFallo = modo }))
            .AddSingleton(Opciones)
            .AddSingleton<IConexionBroker>(_ => new ConexionRabbitMq(Opciones, "NovaTech.Tests.Worker"))
            .AddScoped<ApplicationDbContext>(_ => new SqliteTestDbContext(opcionesDb))
            .AddSingleton<NovaTech.Worker.Correo.IEscritorCorreos>(correos)
            .AddScoped<ProcesadorVentaRealizada>()
            .AddScoped<ProcesadorPagoRegistrado>()
            .AddSingleton<ConsumidorVentasRabbitMq>()
            .BuildServiceProvider();
        host = servicios.GetRequiredService<ConsumidorVentasRabbitMq>();
        return servicios;
    }
}
