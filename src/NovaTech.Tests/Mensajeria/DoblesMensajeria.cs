using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NovaTech.Application.Mensajeria;
using NovaTech.Application.Services;
using NovaTech.Infrastructure.Data;
using NovaTech.Mensajeria;
using NovaTech.Mensajeria.Eventos;
using NovaTech.Tests.Helpers;
using NovaTech.Worker;
using NovaTech.Worker.Consumo;
using NovaTech.Worker.Correo;
using NovaTech.Worker.Procesamiento;

namespace NovaTech.Tests.Mensajeria;

/// <summary>
/// Broker en memoria con la misma forma que la topología real: el exchange de ventas enruta a la cola principal,
/// el exchange por defecto enruta por nombre de cola, un Nack sin reencolar en la principal la manda a la DLQ y
/// <see cref="ExpirarReintentos"/> hace lo que el TTL de la cola de reintento hace en RabbitMQ.
/// </summary>
public sealed class BrokerEnMemoria : IPublicadorMensajes
{
    private readonly Dictionary<string, Queue<MensajeEntrante>> _colas = new()
    {
        [Topologia.ColaAuditoria] = new(),
        [Topologia.ColaReintento] = new(),
        [Topologia.ColaDlq] = new(),
        [Topologia.ColaRecibos] = new(),
        [Topologia.ColaRecibosReintento] = new(),
        [Topologia.ColaRecibosDlq] = new()
    };

    /// <summary>Todo lo que se publicó con confirmación, en orden.</summary>
    public List<MensajeAPublicar> Publicados { get; } = [];

    /// <summary>Si tiene valor, cada publicación lanza esta excepción (broker caído o sin confirmación).</summary>
    public Exception? Fallo { get; set; }

    /// <summary>Intentos concretos que deben fallar, para simular un evento problemático con broker disponible.</summary>
    public HashSet<int> FallarEn { get; } = [];

    /// <summary>Publicaciones que se dejan pasar antes de empezar a fallar con <see cref="Fallo"/>.</summary>
    public int FallarDespuesDe { get; set; }

    public int Intentos { get; private set; }

    public IReadOnlyCollection<MensajeEntrante> Cola(string nombre) => _colas[nombre];

    public Task PublicarAsync(MensajeAPublicar mensaje, CancellationToken cancellationToken = default)
    {
        Intentos++;
        if (Fallo is not null && (FallarEn.Contains(Intentos) || (FallarEn.Count == 0 && Intentos > FallarDespuesDe))) throw Fallo;

        var destino = mensaje.Exchange switch
        {
            Topologia.ExchangeVentas when mensaje.ClaveEnrutamiento == Topologia.ClaveVentaRealizada => Topologia.ColaAuditoria,
            Topologia.ExchangeVentas when mensaje.ClaveEnrutamiento == Topologia.ClavePagoRegistrado => Topologia.ColaRecibos,
            Topologia.ExchangePorDefecto when _colas.ContainsKey(mensaje.ClaveEnrutamiento) => mensaje.ClaveEnrutamiento,
            // mandatory: true en el publicador real; un mensaje sin cola es un error, no una confirmación.
            _ => throw new InvalidOperationException($"Mensaje no enrutable: {mensaje.Exchange}/{mensaje.ClaveEnrutamiento}.")
        };

        Publicados.Add(mensaje);
        var encabezados = new Dictionary<string, object?>(mensaje.Encabezados ?? new Dictionary<string, object?>()) { [Encabezados.Tipo] = mensaje.Tipo };
        _colas[destino].Enqueue(new MensajeEntrante(mensaje.Cuerpo.ToArray(), mensaje.MessageId, mensaje.Tipo, encabezados));
        return Task.CompletedTask;
    }

    /// <summary>El TTL venció: RabbitMQ devuelve (dead-letter) los mensajes de la cola de reintento a la principal.</summary>
    public void ExpirarReintentos()
    {
        while (_colas[Topologia.ColaReintento].TryDequeue(out var m)) _colas[Topologia.ColaAuditoria].Enqueue(m);
        while (_colas[Topologia.ColaRecibosReintento].TryDequeue(out var m)) _colas[Topologia.ColaRecibos].Enqueue(m);
    }

    /// <summary>
    /// Entrega el siguiente mensaje de la cola principal (por defecto la de ventas; <see cref="Topologia.ColaRecibos"/>
    /// para los recibos) al manejador, como lo haría el consumidor real.
    /// </summary>
    public async Task<ResultadoProcesamiento?> EntregarSiguienteAsync(ManejadorEntregas manejador, string cola = Topologia.ColaAuditoria)
    {
        if (!_colas[cola].TryDequeue(out var mensaje)) return null;
        var canal = new CanalEntregaSimulado(this, mensaje, cola);
        var resultado = await manejador.ManejarAsync(mensaje, canal);
        canal.Confirmaciones.Should().Be(1, "cada entrega se confirma exactamente una vez (Ack o Nack)");
        return resultado;
    }

    internal void Reencolar(string cola, MensajeEntrante mensaje) => _colas[cola].Enqueue(mensaje with { Reentregado = true });

    /// <summary>El dead-letter exchange manda el mensaje a la DLQ de la cola de origen.</summary>
    internal void MandarADlq(string cola, MensajeEntrante mensaje) =>
        _colas[cola == Topologia.ColaRecibos ? Topologia.ColaRecibosDlq : Topologia.ColaDlq].Enqueue(mensaje);
}

/// <summary>Ack/Nack de una entrega del <see cref="BrokerEnMemoria"/>, con un gancho para inspeccionar el momento del Ack.</summary>
public sealed class CanalEntregaSimulado : ICanalEntrega
{
    private readonly BrokerEnMemoria? _broker;
    private readonly MensajeEntrante? _mensaje;
    private readonly string _cola;

    public CanalEntregaSimulado(BrokerEnMemoria? broker = null, MensajeEntrante? mensaje = null, string cola = Topologia.ColaAuditoria)
    {
        _broker = broker;
        _mensaje = mensaje;
        _cola = cola;
    }

    public List<string> Eventos { get; } = [];
    public int Confirmaciones => Eventos.Count;
    public Action? AlHacerAck { get; set; }

    public Task AckAsync(CancellationToken cancellationToken = default)
    {
        AlHacerAck?.Invoke();
        Eventos.Add("ack");
        return Task.CompletedTask;
    }

    public Task NackAsync(bool reencolar, CancellationToken cancellationToken = default)
    {
        Eventos.Add(reencolar ? "nack-reencolar" : "nack-dlq");
        if (_broker is not null && _mensaje is not null)
        {
            if (reencolar) _broker.Reencolar(_cola, _mensaje);
            else _broker.MandarADlq(_cola, _mensaje);
        }
        return Task.CompletedTask;
    }
}

/// <summary>Correos en memoria; con <see cref="Fallo"/> simula un disco lleno o sin permisos.</summary>
public sealed class CorreosEnMemoria : IEscritorCorreos
{
    public Dictionary<string, string> Archivos { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Exception? Fallo { get; set; }
    public int Llamadas { get; private set; }

    public Task<string> GuardarAsync(string nombreArchivo, string contenidoEml, CancellationToken cancellationToken = default)
    {
        Llamadas++;
        if (Fallo is not null) throw Fallo;
        Archivos[nombreArchivo] = contenidoEml;
        return Task.FromResult(nombreArchivo);
    }
}

/// <summary>Arma las piezas de la mensajería sobre un escenario de facturación en SQLite.</summary>
public static class ArmadoMensajeria
{
    /// <summary>Emisión con outbox en nombre de quien autoriza: la venta la guardó <see cref="EscenarioFacturacion.Actor"/>.</summary>
    public static EmisionService EmisionConOutbox(EscenarioFacturacion e) =>
        new(e.Context, e.Autorizador, ServiciosPrueba.OpcionesFacturacion(), Options.Create(ServiciosPrueba.OpcionesEcf()),
            ServiciosPrueba.Firmador(), ServiciosPrueba.Emisor(), new BandejaSalida(e.Context));

    public static ProcesadorVentaRealizada Procesador(ApplicationDbContext context, IEscritorCorreos correos,
        ModoSimulacionFallo simulacion = ModoSimulacionFallo.Ninguno, ListLogger<ProcesadorVentaRealizada>? logger = null) =>
        new(context, correos, Options.Create(new WorkerOptions { SimularFallo = simulacion }), logger ?? new ListLogger<ProcesadorVentaRealizada>());

    public static ManejadorEntregas Manejador(ProcesadorVentaRealizada procesador, IPublicadorMensajes reintentos) =>
        new(procesador, reintentos, NullLogger<ManejadorEntregas>.Instance);

    public static FacturacionService FacturacionConOutbox(EscenarioFacturacion e) => ServiciosPrueba.Facturacion(e.Context, e.Actor, new BandejaSalida(e.Context));

    public static ProcesadorPagoRegistrado ProcesadorPago(ApplicationDbContext context, IEscritorCorreos correos,
        ModoSimulacionFallo simulacion = ModoSimulacionFallo.Ninguno, ListLogger<ProcesadorPagoRegistrado>? logger = null) =>
        new(context, correos, Options.Create(new WorkerOptions { SimularFallo = simulacion }), logger ?? new ListLogger<ProcesadorPagoRegistrado>());

    public static ManejadorEntregas ManejadorPagos(ProcesadorPagoRegistrado procesador, IPublicadorMensajes reintentos) =>
        new(procesador, reintentos, NullLogger<ManejadorEntregas>.Instance,
            Topologia.ColaRecibosReintento, Topologia.ColaRecibosDlq, PagoRegistrado.NombreTipo);

    public static ProcesadorOutbox Outbox(ApplicationDbContext context, IPublicadorMensajes publicador) =>
        new(context, publicador, NullLogger<ProcesadorOutbox>.Instance);

    /// <summary>Una entrega tal como llega al consumidor la primera vez (sin x-intento).</summary>
    public static MensajeEntrante Entrega(string cuerpo, string? messageId = null, int? intento = null) =>
        new(Encoding.UTF8.GetBytes(cuerpo), messageId, "VentaRealizada",
            intento is null ? null : new Dictionary<string, object?> { [Encabezados.Intento] = intento.Value });
}
