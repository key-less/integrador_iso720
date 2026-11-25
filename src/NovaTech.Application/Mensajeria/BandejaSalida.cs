using NovaTech.Domain.Entities;
using NovaTech.Infrastructure.Data;
using NovaTech.Mensajeria;
using NovaTech.Mensajeria.Eventos;

namespace NovaTech.Application.Mensajeria;

/// <summary>Bandeja de salida (outbox) de eventos de integración.</summary>
public interface IBandejaSalida
{
    /// <summary>
    /// Agrega el evento al DbContext, <b>sin guardar</b>. Lo graba el <c>SaveChanges</c> de la transacción que lo
    /// llama, de modo que el evento existe si y solo si la operación de negocio se confirmó.
    /// </summary>
    void Agregar(IEventoIntegracion evento);
}

public sealed class BandejaSalida : IBandejaSalida
{
    private readonly ApplicationDbContext _context;

    public BandejaSalida(ApplicationDbContext context)
    {
        _context = context;
    }

    public void Agregar(IEventoIntegracion evento) => _context.MensajesSalida.Add(new MensajeSalida
    {
        EventoId = evento.EventoId,
        Tipo = evento.Tipo,
        ClaveEnrutamiento = evento.ClaveEnrutamiento,
        Contenido = SerializadorEventos.SerializarTexto(evento),
        CreadoEn = evento.OcurridoEn
    });
}
