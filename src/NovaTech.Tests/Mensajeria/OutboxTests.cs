using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NovaTech.Application.Mensajeria;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Mensajeria;
using NovaTech.Mensajeria.Eventos;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Mensajeria;

/// <summary>
/// Productor: el evento VentaRealizada nace en la misma transacción que la factura (outbox) y el publicador solo lo
/// da por publicado cuando el broker lo confirma.
/// </summary>
public class OutboxTests
{
    [Fact]
    public async Task TC70_EmitirPrefactura_GrabaExactamenteUnVentaRealizadaConLosDatosDeLaFactura()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Credito, (e.A, 2));

        var r = await ArmadoMensajeria.EmisionConOutbox(e).EmitirAsync(ventaId);

        r.Exito.Should().BeTrue(r.Mensaje);
        e.Context.ChangeTracker.Clear();
        var mensaje = await e.Context.MensajesSalida.AsNoTracking().SingleAsync();
        var factura = await e.Context.Facturas.AsNoTracking().Include(f => f.Venta).SingleAsync();
        mensaje.Tipo.Should().Be(VentaRealizada.NombreTipo);
        mensaje.ClaveEnrutamiento.Should().Be("venta.realizada");
        mensaje.PublicadoEn.Should().BeNull("todavía no lo ha publicado nadie");
        mensaje.Intentos.Should().Be(0);

        var evento = SerializadorEventos.DeserializarVentaRealizada(System.Text.Encoding.UTF8.GetBytes(mensaje.Contenido));
        evento.EventoId.Should().Be(mensaje.EventoId);
        evento.VentaId.Should().Be(ventaId);
        evento.ClienteId.Should().Be(e.Empresa.Id);
        evento.Total.Should().Be(factura.MontoTotal).And.Be(236m, "2 x 100 + 18 % de ITBIS");
        evento.NumeroVenta.Should().Be(factura.Venta.NumeroVenta);
        evento.NumeroFactura.Should().Be(factura.NumeroFactura);
        evento.Encf.Should().Be(factura.NCF);
        evento.MetodoPago.Should().Be("Credito");
        evento.UsuarioId.Should().Be(e.Actor.Id);
    }

    [Fact]
    public async Task TC71_EmitirDirecto_GrabaElEvento_YUnReintentoConLaMismaClaveNoDuplica()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var emision = ArmadoMensajeria.EmisionConOutbox(e);
        var formulario = e.Formulario(e.Consumidor, MetodoPago.Efectivo, (e.A, 1));

        var primera = await emision.EmitirDirectoAsync(formulario);
        e.Context.ChangeTracker.Clear();
        var reintento = await emision.EmitirDirectoAsync(formulario);

        primera.Exito.Should().BeTrue(primera.Mensaje);
        reintento.Exito.Should().BeTrue();
        reintento.FacturaId.Should().Be(primera.FacturaId, "la misma clave de operación devuelve la misma venta");
        (await e.Context.MensajesSalida.CountAsync()).Should().Be(1, "un reintento idempotente no emite otro evento");
    }

    [Fact]
    public async Task TC72_EmisionRechazada_NoDejaNingunMensajeEnElOutbox()
    {
        var e = await EscenarioFacturacion.CrearAsync(stockA: 1);
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));
        // Otra venta se lleva la última unidad antes de que esta prefactura se emita.
        await e.Context.Inventarios.Where(i => i.ProductoId == e.A.Id).ExecuteUpdateAsync(s => s.SetProperty(i => i.CantidadStock, 0));

        var r = await ArmadoMensajeria.EmisionConOutbox(e).EmitirAsync(ventaId);

        r.Exito.Should().BeFalse();
        e.Context.ChangeTracker.Clear();
        (await e.Context.MensajesSalida.CountAsync()).Should().Be(0, "el evento se revierte junto con la emisión");
        (await e.Context.Facturas.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task TC73_FalloDelMismoSaveChanges_RevierteFacturaYEventoJuntos()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));
        // Un evento con el mismo EventoId ya existe: el índice único hace fallar el SaveChanges de la emisión.
        var bandeja = new BandejaDuplicada(e.Context);
        var emision = new NovaTech.Application.Services.EmisionService(e.Context, e.Autorizador, ServiciosPrueba.OpcionesFacturacion(),
            Options.Create(ServiciosPrueba.OpcionesEcf()), ServiciosPrueba.Firmador(), ServiciosPrueba.Emisor(), bandeja);
        e.Context.MensajesSalida.Add(new MensajeSalida { EventoId = BandejaDuplicada.Id, Tipo = "X", ClaveEnrutamiento = "x", Contenido = "{}" });
        await e.Context.SaveChangesAsync();
        e.Context.ChangeTracker.Clear();

        var accion = () => emision.EmitirAsync(ventaId);

        await accion.Should().ThrowAsync<DbUpdateException>();
        e.Context.ChangeTracker.Clear();
        (await e.Context.Facturas.CountAsync()).Should().Be(0, "sin evento no hay factura: viven en la misma transacción");
        (await e.Context.MensajesSalida.CountAsync()).Should().Be(1, "solo queda la fila previa");
        (await e.Context.Ventas.AsNoTracking().SingleAsync()).EstadoVenta.Should().Be(EstadoVenta.Pendiente);
    }

    [Fact]
    public async Task TC74_DgiiSinConexion_LaFacturaQuedaEmitidaYElEventoTambien()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));
        var emision = new NovaTech.Application.Services.EmisionService(e.Context, e.Autorizador, ServiciosPrueba.OpcionesFacturacion(),
            Options.Create(ServiciosPrueba.OpcionesEcf()), ServiciosPrueba.Firmador(), new EmisorSinConexion(), new BandejaSalida(e.Context));

        var r = await emision.EmitirAsync(ventaId);

        r.Exito.Should().BeTrue("el envío a la DGII ocurre después del commit y se reintenta aparte");
        (await e.Context.MensajesSalida.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task TC75_Publicador_ConConfirmacion_MarcaPublicadoYUsaElEventoIdComoMessageId()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        await e.Emision.EmitirAsync(await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1)));
        await ArmadoMensajeria.EmisionConOutbox(e).EmitirAsync(await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1)));
        var broker = new BrokerEnMemoria();

        var resultado = await ArmadoMensajeria.Outbox(e.Context, broker).PublicarPendientesAsync(10);

        resultado.Publicados.Should().Be(1);
        var fila = await e.Context.MensajesSalida.AsNoTracking().SingleAsync();
        fila.PublicadoEn.Should().NotBeNull();
        var publicado = broker.Publicados.Single();
        publicado.Exchange.Should().Be("novatech.ventas");
        publicado.ClaveEnrutamiento.Should().Be("venta.realizada");
        publicado.MessageId.Should().Be(fila.EventoId.ToString());
        publicado.Tipo.Should().Be("VentaRealizada");
        System.Text.Encoding.UTF8.GetString(publicado.Cuerpo.Span).Should().Be(fila.Contenido, "se publica el JSON exacto que se guardó");
        broker.Cola(Topologia.ColaAuditoria).Should().ContainSingle();
    }

    [Fact]
    public async Task TC76_Publicador_FalloDeUnaFila_NoBloqueaLaPublicacionDeLasSiguientes()
    {
        await using var context = TestDbContextFactory.Create();
        var primera = Fila();
        var segunda = Fila();
        context.MensajesSalida.AddRange(primera, segunda);
        await context.SaveChangesAsync();
        var broker = new BrokerEnMemoria { Fallo = new TimeoutException("No llegó la confirmación del broker.") };
        broker.FallarEn.Add(1);

        var resultado = await ArmadoMensajeria.Outbox(context, broker).PublicarPendientesAsync(10);

        resultado.Fallidos.Should().Be(1);
        resultado.Publicados.Should().Be(1);
        broker.Intentos.Should().Be(2);
        broker.Publicados.Should().ContainSingle().Which.MessageId.Should().Be(segunda.EventoId.ToString());
        context.ChangeTracker.Clear();
        var filas = await context.MensajesSalida.AsNoTracking().OrderBy(m => m.Id).ToListAsync();
        filas[0].Intentos.Should().Be(1);
        filas[0].UltimoError.Should().Contain("TimeoutException").And.Contain("confirmación");
        filas[0].PublicadoEn.Should().BeNull();
        filas[1].Intentos.Should().Be(0);
        filas[1].PublicadoEn.Should().NotBeNull();
    }

    [Fact]
    public async Task TC212_Publicador_ConElBrokerCaido_CortaElLoteTrasLosPrimerosFallosSeguidos()
    {
        await using var context = TestDbContextFactory.Create();
        var filas = Enumerable.Range(0, 5).Select(_ => Fila()).ToArray();
        context.MensajesSalida.AddRange(filas);
        await context.SaveChangesAsync();
        var broker = new BrokerEnMemoria { Fallo = new IOException("Broker caído.") };

        var resultado = await ArmadoMensajeria.Outbox(context, broker).PublicarPendientesAsync(10);

        resultado.Fallidos.Should().Be(ProcesadorOutbox.MaximoFallosSeguidos);
        resultado.Publicados.Should().Be(0);
        broker.Intentos.Should().Be(ProcesadorOutbox.MaximoFallosSeguidos, "no se insiste con el resto del lote");
        context.ChangeTracker.Clear();
        var guardadas = await context.MensajesSalida.AsNoTracking().OrderBy(m => m.Id).ToListAsync();
        guardadas.Take(3).Should().OnlyContain(m => m.Intentos == 1);
        guardadas.Skip(3).Should().OnlyContain(m => m.Intentos == 0);
    }

    [Fact]
    public async Task TC77_Publicador_CuandoElBrokerVuelve_PublicaLosPendientesEnOrdenYNoRepiteLosPublicados()
    {
        await using var context = TestDbContextFactory.Create();
        var a = Fila();
        var b = Fila();
        var c = Fila();
        context.MensajesSalida.AddRange(a, b, c);
        await context.SaveChangesAsync();
        // La segunda publicación falla: la primera queda publicada, la segunda y tercera pendientes.
        var broker = new BrokerEnMemoria { Fallo = new IOException("Conexión reiniciada."), FallarDespuesDe = 1 };
        await ArmadoMensajeria.Outbox(context, broker).PublicarPendientesAsync(10);

        broker.Fallo = null;
        var resultado = await ArmadoMensajeria.Outbox(context, broker).PublicarPendientesAsync(10);

        resultado.Publicados.Should().Be(2);
        broker.Publicados.Select(p => p.MessageId).Should().Equal(a.EventoId.ToString(), b.EventoId.ToString(), c.EventoId.ToString());
        (await context.MensajesSalida.CountAsync(m => m.PublicadoEn == null)).Should().Be(0);
        (await context.MensajesSalida.AsNoTracking().SingleAsync(m => m.Id == b.Id)).Intentos.Should().Be(1, "conserva el historial del fallo");
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 4)]
    [InlineData(2, 8)]
    [InlineData(4, 32)]
    [InlineData(5, 60)]
    [InlineData(50, 60)]
    public void TC78_Backoff_DuplicaLaEsperaConCadaFalloSeguidoHastaElTecho(int fallos, int segundos)
    {
        PublicadorOutbox.CalcularEspera(fallos, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(60))
            .Should().Be(TimeSpan.FromSeconds(segundos));
    }

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(50, 50)]
    public void TC211_TamanoLoteConfigurado_SeAjustaAUnMinimoDeUno(int configurado, int esperado)
    {
        PublicadorOutbox.TamanoLoteEfectivo(configurado).Should().Be(esperado);
    }

    [Fact]
    public async Task TC79_PublicadorDeshabilitado_NoArrancaNiTocaElBroker()
    {
        var broker = new BrokerEnMemoria();
        var servicios = new ServiceCollection()
            .AddScoped(_ => TestDbContextFactory.Create())
            .AddScoped(sp => new ProcesadorOutbox(sp.GetRequiredService<NovaTech.Infrastructure.Data.ApplicationDbContext>(), broker, NullLogger<ProcesadorOutbox>.Instance))
            .BuildServiceProvider();
        var publicador = new PublicadorOutbox(servicios.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new MensajeriaOptions { Habilitada = false }), NullLogger<PublicadorOutbox>.Instance);

        await publicador.StartAsync(CancellationToken.None);
        await publicador.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5));

        publicador.ExecuteTask.IsCompletedSuccessfully.Should().BeTrue("con Habilitada = false el servicio termina enseguida");
        broker.Intentos.Should().Be(0);
    }

    [Fact]
    public async Task TC80_PublicadorHabilitado_VaciaElOutboxEnSegundoPlano()
    {
        var conexion = new Microsoft.Data.Sqlite.SqliteConnection("DataSource=:memory:");
        await conexion.OpenAsync();
        var opciones = new DbContextOptionsBuilder<NovaTech.Infrastructure.Data.ApplicationDbContext>().UseSqlite(conexion).Options;
        await using (var inicial = new SqliteTestDbContext(opciones))
        {
            await inicial.Database.EnsureCreatedAsync();
            inicial.MensajesSalida.Add(Fila());
            await inicial.SaveChangesAsync();
        }

        var broker = new BrokerEnMemoria();
        var servicios = new ServiceCollection()
            .AddScoped<NovaTech.Infrastructure.Data.ApplicationDbContext>(_ => new SqliteTestDbContext(opciones))
            .AddScoped(sp => new ProcesadorOutbox(sp.GetRequiredService<NovaTech.Infrastructure.Data.ApplicationDbContext>(), broker, NullLogger<ProcesadorOutbox>.Instance))
            .BuildServiceProvider();
        var publicador = new PublicadorOutbox(servicios.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new MensajeriaOptions { Habilitada = true, IntervaloSegundos = 1 }), NullLogger<PublicadorOutbox>.Instance);

        await publicador.StartAsync(CancellationToken.None);
        var limite = DateTime.UtcNow.AddSeconds(10);
        while (broker.Publicados.Count == 0 && DateTime.UtcNow < limite) await Task.Delay(50);
        await publicador.StopAsync(CancellationToken.None);

        broker.Publicados.Should().ContainSingle();
        await using var verificacion = new SqliteTestDbContext(opciones);
        (await verificacion.MensajesSalida.SingleAsync()).PublicadoEn.Should().NotBeNull();
        await conexion.DisposeAsync();
    }

    [Fact]
    public void TC81_ContratoDelEvento_ViajaEnCamelCaseConLosCamposDelEnunciado()
    {
        var evento = new VentaRealizada(Guid.NewGuid(), new DateTime(2026, 11, 21, 14, 3, 0, DateTimeKind.Utc), 42, 7,
            new DateTime(2026, 11, 21, 14, 3, 0, DateTimeKind.Utc), 11800.00m, "VEN-000042", "FAC-000042", "E310000000042", "Credito", 3);

        using var json = JsonDocument.Parse(SerializadorEventos.SerializarTexto(evento));
        var raiz = json.RootElement;

        raiz.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo(
            "eventoId", "tipo", "version", "ocurridoEn", "ventaId", "clienteId", "fecha", "total",
            "numeroVenta", "numeroFactura", "encf", "metodoPago", "usuarioId");
        raiz.GetProperty("tipo").GetString().Should().Be("VentaRealizada");
        raiz.GetProperty("version").GetInt32().Should().Be(1);
        raiz.GetProperty("ventaId").GetInt32().Should().Be(42);
        raiz.GetProperty("total").GetDecimal().Should().Be(11800.00m);
        raiz.GetProperty("fecha").GetString().Should().Be("2026-11-21T14:03:00Z", "las fechas viajan en UTC ISO 8601");
        SerializadorEventos.DeserializarVentaRealizada(System.Text.Encoding.UTF8.GetBytes(raiz.GetRawText())).Should().Be(evento);
    }

    private static MensajeSalida Fila()
    {
        var evento = new VentaRealizada(Guid.NewGuid(), DateTime.UtcNow, 1, 1, DateTime.UtcNow, 100m, "V-1", "F-1", "E310000000001", "Efectivo", 1);
        return new MensajeSalida
        {
            EventoId = evento.EventoId,
            Tipo = evento.Tipo,
            ClaveEnrutamiento = evento.ClaveEnrutamiento,
            Contenido = SerializadorEventos.SerializarTexto(evento),
            CreadoEn = evento.OcurridoEn
        };
    }

    /// <summary>Bandeja que siempre agrega el mismo EventoId, para provocar un fallo en el SaveChanges de la emisión.</summary>
    private sealed class BandejaDuplicada : IBandejaSalida
    {
        public static readonly Guid Id = Guid.NewGuid();
        private readonly NovaTech.Infrastructure.Data.ApplicationDbContext _context;

        public BandejaDuplicada(NovaTech.Infrastructure.Data.ApplicationDbContext context) => _context = context;

        public void Agregar(IEventoIntegracion evento) => _context.MensajesSalida.Add(new MensajeSalida
        {
            EventoId = Id,
            Tipo = evento.Tipo,
            ClaveEnrutamiento = evento.ClaveEnrutamiento,
            Contenido = SerializadorEventos.SerializarTexto(evento)
        });
    }
}
