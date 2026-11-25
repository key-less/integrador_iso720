using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Mensajeria;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Infrastructure.Data;
using NovaTech.Mensajeria;
using NovaTech.Mensajeria.Eventos;
using NovaTech.Tests.Facturacion;
using NovaTech.Tests.Helpers;
using NovaTech.Worker;
using NovaTech.Worker.Procesamiento;

namespace NovaTech.Tests.Mensajeria;

/// <summary>
/// Evento <c>PagoRegistrado</c> (paso 3 del contrato §6): el cobro lo graba en el outbox dentro de su transacción y el
/// Worker lo convierte en el correo con el recibo de ingreso. Mismo patrón que <c>VentaRealizada</c>, con su propia
/// cola (<c>novatech.recibos.pagos</c>), reintento y DLQ.
/// </summary>
public class PagoRegistradoTests
{
    /// <summary>Factura a crédito de 236.00 (2 x 100 + 18 % de ITBIS) con su cuenta por cobrar.</summary>
    private static async Task<(EscenarioFacturacion E, int FacturaId, int CuentaId)> ConCuentaAsync(int unidades = 2)
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, unidades));
        return (e, facturaId, await e.CuentaDeAsync(facturaId));
    }

    private static PagoCuentaViewModel Cobro(int cuentaId, decimal monto, Guid? clave = null, MetodoPago metodo = MetodoPago.Transferencia, string? referencia = "TRX-186") => new()
    {
        CuentaId = cuentaId,
        Monto = monto,
        MetodoPago = metodo,
        Referencia = referencia,
        ClaveOperacion = clave ?? Guid.NewGuid()
    };

    private static PagoRegistrado Evento(MensajeSalida fila) =>
        SerializadorEventos.DeserializarPagoRegistrado(Encoding.UTF8.GetBytes(fila.Contenido));

    /// <summary>Un cobro de 100.00 sobre la cuenta, publicado en el broker en memoria tal como lo haría la Web.</summary>
    private static async Task<(EscenarioFacturacion E, BrokerEnMemoria Broker, CorreosEnMemoria Correos, int FacturaId)> CobroPublicadoAsync()
    {
        var (e, facturaId, cuentaId) = await ConCuentaAsync();
        (await ArmadoMensajeria.FacturacionConOutbox(e).RegistrarPagoAsync(Cobro(cuentaId, 100m))).Exito.Should().BeTrue();
        e.Context.ChangeTracker.Clear();
        var broker = new BrokerEnMemoria();
        (await ArmadoMensajeria.Outbox(e.Context, broker).PublicarPendientesAsync(10)).Publicados.Should().Be(1);
        e.Context.ChangeTracker.Clear();
        return (e, broker, new CorreosEnMemoria(), facturaId);
    }

    // ---- Productor ----------------------------------------------------------------------------------------

    [Fact]
    public async Task TC186_UnCobroNuevo_GrabaExactamenteUnPagoRegistradoConLosDatosDelRecibo()
    {
        var (e, facturaId, cuentaId) = await ConCuentaAsync();

        var r = await ArmadoMensajeria.FacturacionConOutbox(e).RegistrarPagoAsync(Cobro(cuentaId, 100m));

        r.Exito.Should().BeTrue(r.Mensaje);
        e.Context.ChangeTracker.Clear();
        var fila = await e.Context.MensajesSalida.AsNoTracking().SingleAsync();
        var pago = await e.Context.Pagos.AsNoTracking().SingleAsync();
        fila.Tipo.Should().Be(PagoRegistrado.NombreTipo);
        fila.ClaveEnrutamiento.Should().Be("pago.registrado");
        fila.PublicadoEn.Should().BeNull("todavía no lo ha publicado nadie");

        var evento = Evento(fila);
        evento.EventoId.Should().Be(fila.EventoId);
        evento.PagoId.Should().Be(pago.Id, "el evento lleva el Id del cobro, que la base asigna al guardar");
        evento.NumeroRecibo.Should().Be(pago.NumeroRecibo).And.Be("REC-00000001");
        evento.CuentaPorCobrarId.Should().Be(cuentaId);
        evento.FacturaId.Should().Be(facturaId);
        evento.NumeroFactura.Should().Be(await e.Context.Facturas.Where(f => f.Id == facturaId).Select(f => f.NumeroFactura).SingleAsync());
        evento.ClienteId.Should().Be(e.Empresa.Id);
        evento.Monto.Should().Be(100m);
        evento.SaldoNuevo.Should().Be(136m).And.Be(r.SaldoRestante!.Value);
        evento.MetodoPago.Should().Be("Transferencia");
        evento.UsuarioId.Should().Be(e.Actor.Id);

        var json = JsonDocument.Parse(fila.Contenido).RootElement;
        json.GetProperty("tipo").GetString().Should().Be("PagoRegistrado");
        json.GetProperty("version").GetInt32().Should().Be(1);
        json.GetProperty("saldoNuevo").GetDecimal().Should().Be(136m, "camelCase, igual que el resto de los eventos");
    }

    [Fact]
    public async Task TC187_UnReintentoConLaMismaClave_OUnCobroRechazado_NoGrabanNingunEvento()
    {
        var (e, _, cuentaId) = await ConCuentaAsync();
        var servicio = ArmadoMensajeria.FacturacionConOutbox(e);
        var clave = Guid.NewGuid();

        var primero = await servicio.RegistrarPagoAsync(Cobro(cuentaId, 100m, clave));
        e.Context.ChangeTracker.Clear();
        var reintento = await servicio.RegistrarPagoAsync(Cobro(cuentaId, 100m, clave));
        var excede = await servicio.RegistrarPagoAsync(Cobro(cuentaId, 5_000m));
        var invalido = await servicio.RegistrarPagoAsync(Cobro(cuentaId, 10m, metodo: MetodoPago.Credito));
        var inexistente = await servicio.RegistrarPagoAsync(Cobro(999_999, 10m));

        primero.Exito.Should().BeTrue();
        reintento.Exito.Should().BeTrue();
        reintento.EsReintento.Should().BeTrue();
        excede.Exito.Should().BeFalse();
        invalido.Exito.Should().BeFalse();
        inexistente.Exito.Should().BeFalse();
        e.Context.ChangeTracker.Clear();
        (await e.Context.Pagos.CountAsync()).Should().Be(1);
        (await e.Context.MensajesSalida.CountAsync()).Should().Be(1, "solo el primer cobro emite evento; el reintento y los rechazos no");
    }

    [Fact]
    public async Task TC188_SiFallaElGuardadoDelEvento_ElCobroSeRevierteConEl()
    {
        var (e, _, cuentaId) = await ConCuentaAsync();
        var repetido = Guid.NewGuid();
        e.Context.MensajesSalida.Add(new MensajeSalida { EventoId = repetido, Tipo = "X", ClaveEnrutamiento = "x", Contenido = "{}" });
        await e.Context.SaveChangesAsync();
        e.Context.ChangeTracker.Clear();
        var servicio = ServiciosPrueba.Facturacion(e.Context, e.Actor, new BandejaConIdFijo(e.Context, repetido));

        var accion = () => servicio.RegistrarPagoAsync(Cobro(cuentaId, 100m));

        await accion.Should().ThrowAsync<DbUpdateException>();
        e.Context.ChangeTracker.Clear();
        (await e.Context.Pagos.CountAsync()).Should().Be(0, "sin evento no hay cobro: viven en la misma transacción");
        (await e.Context.CuentasPorCobrar.AsNoTracking().Where(c => c.Id == cuentaId).Select(c => c.SaldoPendiente).SingleAsync())
            .Should().Be(236m, "el saldo vuelve a su valor");
        (await e.Context.MensajesSalida.CountAsync()).Should().Be(1, "solo queda la fila previa");
        (await e.Context.Secuencias.AsNoTracking().Where(s => s.Clave == Secuencia.Recibo).Select(s => s.Siguiente).ToListAsync())
            .Should().OnlyContain(n => n == 1, "el número de recibo tampoco se consumió: no queda un hueco");
    }

    [Fact]
    public async Task TC189_LaSolicitudQuePierdeLaCarrera_DevuelveElReciboSinEmitirOtroEvento()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 1));   // 118.00
        var cuentaId = await e.CuentaDeAsync(facturaId);
        var clave = Guid.NewGuid();
        PagoCuentaViewModel Formulario() => Cobro(cuentaId, 118m, clave, MetodoPago.Efectivo, null);

        ResultadoPago? primera = null;
        var carrera = new PrimeraSolicitudGanaLaCarrera(async () =>
        {
            primera = await ArmadoMensajeria.FacturacionConOutbox(e).RegistrarPagoAsync(Formulario());
            e.Context.ChangeTracker.Clear();
        });
        var opciones = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(e.Context.Database.GetDbConnection())
            .AddInterceptors(carrera)
            .Options;
        await using var contextoSegunda = new SqliteTestDbContext(opciones);

        var segunda = await ServiciosPrueba.Facturacion(contextoSegunda, e.Actor, new BandejaSalida(contextoSegunda)).RegistrarPagoAsync(Formulario());

        primera!.Exito.Should().BeTrue(primera.Mensaje);
        segunda.Exito.Should().BeTrue();
        segunda.EsReintento.Should().BeTrue();
        segunda.PagoId.Should().Be(primera.PagoId);
        (await e.Context.Pagos.CountAsync()).Should().Be(1);
        (await e.Context.MensajesSalida.CountAsync()).Should().Be(1, "el cobro existe una vez y su evento también");
    }

    [Fact]
    public async Task TC190_SinBandejaDeSalida_ElCobroFuncionaIgualYNoSePublicaNada()
    {
        var (e, _, cuentaId) = await ConCuentaAsync();

        var r = await e.Facturacion.RegistrarPagoAsync(Cobro(cuentaId, 100m));

        r.Exito.Should().BeTrue(r.Mensaje);
        (await e.Context.MensajesSalida.CountAsync()).Should().Be(0);
    }

    // ---- Contrato ----------------------------------------------------------------------------------------

    [Fact]
    public void TC191_Contrato_LaTopologiaDeclaraLaColaDeRecibosConSuReintentoYSuDlq_Y_ElEventoSeEnrutaPorSuClave()
    {
        Topologia.Colas.Select(c => c.Nombre).Should().Contain([Topologia.ColaRecibos, Topologia.ColaRecibosReintento, Topologia.ColaRecibosDlq]);
        Topologia.Enlaces.Should().Contain(new Topologia.Enlace(Topologia.ColaRecibos, Topologia.ExchangeVentas, "pago.registrado"));
        Topologia.Enlaces.Should().Contain(new Topologia.Enlace(Topologia.ColaRecibosDlq, Topologia.ExchangeMuertos, Topologia.ColaRecibosDlq));

        var recibos = Topologia.Colas.Single(c => c.Nombre == Topologia.ColaRecibos).Argumentos;
        recibos["x-dead-letter-exchange"].Should().Be(Topologia.ExchangeMuertos);
        recibos["x-dead-letter-routing-key"].Should().Be(Topologia.ColaRecibosDlq);
        var reintento = Topologia.Colas.Single(c => c.Nombre == Topologia.ColaRecibosReintento).Argumentos;
        reintento["x-message-ttl"].Should().Be(5000);
        reintento["x-dead-letter-routing-key"].Should().Be(Topologia.ColaRecibos);

        var evento = new PagoRegistrado(Guid.NewGuid(), DateTime.UtcNow, 1, "REC-00000001", 2, 3, "FAC-000003", 4, 100m, 0m, "Efectivo", null);
        evento.ClaveEnrutamiento.Should().Be("pago.registrado");
        var ida = SerializadorEventos.DeserializarPagoRegistrado(Encoding.UTF8.GetBytes(SerializadorEventos.SerializarTexto(evento)));
        ida.Should().Be(evento, "serializar y deserializar no pierde nada, incluido un saldo nuevo de 0");
    }

    [Theory]
    [InlineData("eventoId")]
    [InlineData("pagoId")]
    [InlineData("numeroRecibo")]
    [InlineData("cuentaPorCobrarId")]
    [InlineData("facturaId")]
    [InlineData("clienteId")]
    [InlineData("monto")]
    [InlineData("saldoNuevo")]
    public void TC192_UnCampoObligatorioAusente_EsUnEventoInvalido(string campo)
    {
        var evento = new PagoRegistrado(Guid.NewGuid(), DateTime.UtcNow, 1, "REC-00000001", 2, 3, "FAC-000003", 4, 100m, 0m, "Efectivo", 7);
        var json = JsonDocument.Parse(SerializadorEventos.SerializarTexto(evento)).RootElement;
        var sin = new Dictionary<string, JsonElement>(json.EnumerateObject().Where(p => p.Name != campo).Select(p => KeyValuePair.Create(p.Name, p.Value)));

        var accion = () => SerializadorEventos.DeserializarPagoRegistrado(JsonSerializer.SerializeToUtf8Bytes(sin));

        accion.Should().Throw<EventoInvalidoException>().WithMessage($"*{campo}*");
    }

    [Fact]
    public void TC193_UnMensajeDeOtroTipo_OConValoresInvalidos_EsUnEventoInvalido()
    {
        var venta = SerializadorEventos.SerializarTexto(new VentaRealizada(Guid.NewGuid(), DateTime.UtcNow, 1, 1, DateTime.UtcNow, 10m, null, null, null, null, 1));
        var negativo = SerializadorEventos.SerializarTexto(new PagoRegistrado(Guid.NewGuid(), DateTime.UtcNow, 1, "REC-1", 2, 3, null, 4, 0m, -1m, null, null));

        ((Action)(() => SerializadorEventos.DeserializarPagoRegistrado(Encoding.UTF8.GetBytes(venta)))).Should().Throw<EventoInvalidoException>().WithMessage("*PagoRegistrado*");
        ((Action)(() => SerializadorEventos.DeserializarPagoRegistrado(Encoding.UTF8.GetBytes(negativo)))).Should().Throw<EventoInvalidoException>().WithMessage("*monto*saldoNuevo*");
        ((Action)(() => SerializadorEventos.DeserializarVentaRealizada(Encoding.UTF8.GetBytes(SerializadorEventos.SerializarTexto(
            new PagoRegistrado(Guid.NewGuid(), DateTime.UtcNow, 1, "REC-1", 2, 3, null, 4, 1m, 0m, null, null)))))).Should().Throw<EventoInvalidoException>();
    }

    // ---- Consumidor --------------------------------------------------------------------------------------

    [Fact]
    public async Task TC194_EventoValido_HaceLasAccionesYGeneraElCorreoConElRecibo()
    {
        var (e, broker, correos, _) = await CobroPublicadoAsync();
        var manejador = ArmadoMensajeria.ManejadorPagos(ArmadoMensajeria.ProcesadorPago(e.Context, correos), broker);
        broker.Cola(Topologia.ColaRecibos).Should().ContainSingle("la clave pago.registrado llega a la cola de recibos");
        broker.Cola(Topologia.ColaAuditoria).Should().BeEmpty("y no a la de ventas");

        var resultado = await broker.EntregarSiguienteAsync(manejador, Topologia.ColaRecibos);

        resultado!.Decision.Should().Be(DecisionMensaje.Ack);
        e.Context.ChangeTracker.Clear();
        var pago = await e.Context.Pagos.AsNoTracking().SingleAsync();
        var procesado = await e.Context.MensajesProcesados.AsNoTracking().SingleAsync();
        procesado.Tipo.Should().Be("PagoRegistrado");
        procesado.Consumidor.Should().Be("NovaTech.Worker.Recibos");

        var auditoria = await e.Context.RegistrosAuditoria.AsNoTracking().SingleAsync(a => a.Accion == "PagoRegistradoRecibido");
        auditoria.EntidadId.Should().Be("REC-00000001");
        var numeroFactura = await e.Context.Facturas.AsNoTracking().Select(f => f.NumeroFactura).SingleAsync();
        auditoria.Detalle.Should().Contain(numeroFactura).And.NotContain("ATENCIÓN");

        var notificacion = await e.Context.NotificacionesPago.AsNoTracking().SingleAsync();
        notificacion.PagoId.Should().Be(pago.Id);
        notificacion.EventoId.Should().Be(procesado.EventoId);
        notificacion.NumeroRecibo.Should().Be("REC-00000001");
        notificacion.ClienteEmail.Should().Be("e@test.com");
        notificacion.Asunto.Should().Contain("REC-00000001");
        var eml = correos.Archivos[notificacion.RutaArchivo];
        eml.Should().Contain("To: e@test.com").And.Contain("Content-Type: text/html; charset=utf-8");
        eml.Should().Contain("REC-00000001").And.Contain("Transferencia").And.Contain("TRX-186")
            .And.Contain("236.00", "monto de la factura y saldo anterior")
            .And.Contain("100.00", "pago recibido")
            .And.Contain("136.00", "saldo pendiente")
            .And.Contain("Estimado(a)");
        (await e.Context.NotificacionesVenta.CountAsync()).Should().Be(0, "un recibo no es una notificación de venta");
        (await e.Context.ResumenesVentasDiarios.CountAsync()).Should().Be(0, "el resumen de ventas no cuenta cobros");
        broker.Cola(Topologia.ColaRecibosDlq).Should().BeEmpty();
    }

    [Fact]
    public async Task TC195_ElCobroQueSaldaLaCuenta_DiceQueQuedoSaldada()
    {
        var (e, _, cuentaId) = await ConCuentaAsync();
        (await ArmadoMensajeria.FacturacionConOutbox(e).RegistrarPagoAsync(Cobro(cuentaId, 236m, metodo: MetodoPago.Efectivo, referencia: null))).Exito.Should().BeTrue();
        var broker = new BrokerEnMemoria();
        await ArmadoMensajeria.Outbox(e.Context, broker).PublicarPendientesAsync(10);
        var correos = new CorreosEnMemoria();

        await broker.EntregarSiguienteAsync(ArmadoMensajeria.ManejadorPagos(ArmadoMensajeria.ProcesadorPago(e.Context, correos), broker), Topologia.ColaRecibos);

        correos.Archivos.Values.Single().Should().Contain("Su cuenta quedó saldada").And.NotContain("Referencia");
    }

    [Fact]
    public async Task TC196_Duplicado_SeProcesaUnaSolaVezYSeConfirmaConLog()
    {
        var (e, broker, correos, _) = await CobroPublicadoAsync();
        var original = broker.Cola(Topologia.ColaRecibos).Single();
        await broker.PublicarAsync(new MensajeAPublicar(Topologia.ExchangeVentas, Topologia.ClavePagoRegistrado, original.MessageId!, "PagoRegistrado", original.Cuerpo));
        var logger = new ListLogger<ProcesadorPagoRegistrado>();
        var manejador = ArmadoMensajeria.ManejadorPagos(ArmadoMensajeria.ProcesadorPago(e.Context, correos, logger: logger), broker);

        var primera = await broker.EntregarSiguienteAsync(manejador, Topologia.ColaRecibos);
        var segunda = await broker.EntregarSiguienteAsync(manejador, Topologia.ColaRecibos);

        primera!.Duplicado.Should().BeFalse();
        segunda!.Duplicado.Should().BeTrue();
        segunda.Decision.Should().Be(DecisionMensaje.Ack);
        e.Context.ChangeTracker.Clear();
        (await e.Context.MensajesProcesados.CountAsync()).Should().Be(1);
        (await e.Context.NotificacionesPago.CountAsync()).Should().Be(1, "un solo correo por recibo");
        (await e.Context.RegistrosAuditoria.CountAsync(a => a.Accion == "PagoRegistradoRecibido")).Should().Be(1);
        correos.Llamadas.Should().Be(1, "el duplicado no escribe otro .eml");
        logger.Entries.Should().Contain(x => x.Message.Contains("duplicado ignorado"));
    }

    [Fact]
    public async Task TC197_MensajePoison_SinUnCampoObligatorio_VaALaDlqDeRecibosSinReintentos()
    {
        var (e, broker, correos, _) = await CobroPublicadoAsync();
        var original = broker.Cola(Topologia.ColaRecibos).Single();
        var json = JsonDocument.Parse(original.Cuerpo.ToArray()).RootElement;
        var sinSaldo = new Dictionary<string, JsonElement>(json.EnumerateObject().Where(p => p.Name != "saldoNuevo").Select(p => KeyValuePair.Create(p.Name, p.Value)));
        // Dos mensajes rotos, en un broker aparte: uno sin saldoNuevo y otro con JSON cortado.
        var roto = new BrokerEnMemoria();
        await roto.PublicarAsync(new MensajeAPublicar(Topologia.ExchangeVentas, Topologia.ClavePagoRegistrado, Guid.NewGuid().ToString(), "PagoRegistrado", JsonSerializer.SerializeToUtf8Bytes(sinSaldo)));
        await roto.PublicarAsync(new MensajeAPublicar(Topologia.ExchangeVentas, Topologia.ClavePagoRegistrado, Guid.NewGuid().ToString(), "PagoRegistrado", Encoding.UTF8.GetBytes("{\"pagoId\":\"x\",")));
        var manejador = ArmadoMensajeria.ManejadorPagos(ArmadoMensajeria.ProcesadorPago(e.Context, correos), roto);

        var primero = await roto.EntregarSiguienteAsync(manejador, Topologia.ColaRecibos);
        var segundo = await roto.EntregarSiguienteAsync(manejador, Topologia.ColaRecibos);

        primero!.Decision.Should().Be(DecisionMensaje.EnviarADlq);
        segundo!.Decision.Should().Be(DecisionMensaje.EnviarADlq);
        roto.Cola(Topologia.ColaRecibosDlq).Should().HaveCount(2);
        roto.Cola(Topologia.ColaDlq).Should().BeEmpty("cada cola tiene su DLQ");
        roto.Cola(Topologia.ColaRecibosReintento).Should().BeEmpty("un poison no se reintenta");
        e.Context.ChangeTracker.Clear();
        (await e.Context.NotificacionesPago.CountAsync()).Should().Be(0);
        (await e.Context.MensajesProcesados.CountAsync()).Should().Be(0);
        correos.Llamadas.Should().Be(0);
    }

    [Fact]
    public async Task TC198_ErrorTransitorio_PasaPorLaColaDeReintentoDeRecibosYAlTercerReintentoVaALaDlq()
    {
        var (e, broker, correos, _) = await CobroPublicadoAsync();
        var manejador = ArmadoMensajeria.ManejadorPagos(
            ArmadoMensajeria.ProcesadorPago(e.Context, correos, ModoSimulacionFallo.Transitorio), broker);

        var intentos = new List<DecisionMensaje>();
        for (var i = 0; i < 4; i++)
        {
            var r = await broker.EntregarSiguienteAsync(manejador, Topologia.ColaRecibos);
            intentos.Add(r!.Decision);
            if (r.Decision == DecisionMensaje.Reintentar)
            {
                broker.Cola(Topologia.ColaRecibosReintento).Should().ContainSingle("el reintento va a la cola de recibos, no a la de ventas");
                broker.Cola(Topologia.ColaReintento).Should().BeEmpty();
                broker.ExpirarReintentos();
            }
        }

        intentos.Should().Equal(DecisionMensaje.Reintentar, DecisionMensaje.Reintentar, DecisionMensaje.Reintentar, DecisionMensaje.EnviarADlq);
        broker.Cola(Topologia.ColaRecibosDlq).Should().ContainSingle();
        broker.Cola(Topologia.ColaDlq).Should().BeEmpty();
        // El mensaje republicado conserva su tipo y sube el x-intento.
        broker.Publicados.Where(p => p.ClaveEnrutamiento == Topologia.ColaRecibosReintento).Select(p => p.Tipo).Should().OnlyContain(t => t == "PagoRegistrado");
        broker.Publicados.Where(p => p.ClaveEnrutamiento == Topologia.ColaRecibosReintento)
            .Select(p => (int)p.Encabezados![Encabezados.Intento]!).Should().Equal(1, 2, 3);
    }

    [Fact]
    public async Task TC199_ElAckLlegaDespuesDelCommit_YUnFalloDeCorreoNoDejaNadaGrabado()
    {
        var (e, broker, _, _) = await CobroPublicadoAsync();
        var mensaje = broker.Cola(Topologia.ColaRecibos).Single();
        var conFallo = new CorreosEnMemoria { Fallo = new IOException("disco lleno") };
        var manejador = ArmadoMensajeria.ManejadorPagos(ArmadoMensajeria.ProcesadorPago(e.Context, conFallo), broker);

        var fallido = await manejador.ManejarAsync(mensaje, new CanalEntregaSimulado());

        fallido.Decision.Should().Be(DecisionMensaje.Reintentar);
        e.Context.ChangeTracker.Clear();
        (await e.Context.MensajesProcesados.CountAsync()).Should().Be(0, "la reserva de idempotencia se revierte con el resto");
        (await e.Context.NotificacionesPago.CountAsync()).Should().Be(0);

        var buenos = new CorreosEnMemoria();
        var canal = new CanalEntregaSimulado();
        var notificacionesAlConfirmar = -1;
        canal.AlHacerAck = () => notificacionesAlConfirmar = e.Context.NotificacionesPago.AsNoTracking().Count();
        var exitoso = await ArmadoMensajeria.ManejadorPagos(ArmadoMensajeria.ProcesadorPago(e.Context, buenos), broker).ManejarAsync(mensaje, canal);

        exitoso.Decision.Should().Be(DecisionMensaje.Ack);
        notificacionesAlConfirmar.Should().Be(1, "cuando el broker recibe el Ack, la notificación ya está confirmada en la base");
    }

    [Fact]
    public async Task TC200_UnCobroInexistente_EsPermanente_YVaALaDlq()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var evento = new PagoRegistrado(Guid.NewGuid(), DateTime.UtcNow, 9_999, "REC-00009999", 1, 1, "FAC-000001", e.Empresa.Id, 50m, 0m, "Efectivo", null);
        var broker = new BrokerEnMemoria();
        await broker.PublicarAsync(new MensajeAPublicar(Topologia.ExchangeVentas, Topologia.ClavePagoRegistrado, evento.EventoId.ToString(),
            "PagoRegistrado", Encoding.UTF8.GetBytes(SerializadorEventos.SerializarTexto(evento))));

        var r = await broker.EntregarSiguienteAsync(ArmadoMensajeria.ManejadorPagos(ArmadoMensajeria.ProcesadorPago(e.Context, new CorreosEnMemoria()), broker), Topologia.ColaRecibos);

        r!.Decision.Should().Be(DecisionMensaje.EnviarADlq);
        broker.Cola(Topologia.ColaRecibosDlq).Should().ContainSingle();
        (await e.Context.MensajesProcesados.CountAsync()).Should().Be(0);
    }

    // ---- Apoyo -------------------------------------------------------------------------------------------

    /// <summary>Bandeja que siempre agrega el mismo EventoId, para provocar un fallo en el segundo SaveChanges del cobro.</summary>
    private sealed class BandejaConIdFijo(ApplicationDbContext context, Guid id) : IBandejaSalida
    {
        public void Agregar(IEventoIntegracion evento) => context.MensajesSalida.Add(new MensajeSalida
        {
            EventoId = id,
            Tipo = evento.Tipo,
            ClaveEnrutamiento = evento.ClaveEnrutamiento,
            Contenido = SerializadorEventos.SerializarTexto(evento)
        });
    }

    /// <summary>Ejecuta una acción una sola vez, justo antes de que el contexto abra su primera transacción.</summary>
    private sealed class PrimeraSolicitudGanaLaCarrera(Func<Task> accion) : Microsoft.EntityFrameworkCore.Diagnostics.DbTransactionInterceptor
    {
        private bool _ejecutada;

        public override async ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<System.Data.Common.DbTransaction>> TransactionStartingAsync(
            System.Data.Common.DbConnection connection, Microsoft.EntityFrameworkCore.Diagnostics.TransactionStartingEventData eventData,
            Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<System.Data.Common.DbTransaction> result, CancellationToken cancellationToken = default)
        {
            if (!_ejecutada)
            {
                _ejecutada = true;
                await accion();
            }

            return result;
        }
    }
}
