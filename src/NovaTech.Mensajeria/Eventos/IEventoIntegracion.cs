namespace NovaTech.Mensajeria.Eventos;

/// <summary>
/// Evento que cruza la frontera del proceso (Web → broker → Worker). Todo evento lleva un identificador único,
/// que es su clave de idempotencia, y una versión del contrato, para que el consumidor pueda convivir con
/// productores más nuevos o más viejos.
/// </summary>
public interface IEventoIntegracion
{
    Guid EventoId { get; }
    string Tipo { get; }
    int Version { get; }
    DateTime OcurridoEn { get; }

    /// <summary>Routing key con la que se publica en el exchange de su dominio.</summary>
    string ClaveEnrutamiento { get; }
}
