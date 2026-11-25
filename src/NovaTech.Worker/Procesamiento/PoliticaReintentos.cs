using System.Data.Common;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NovaTech.Mensajeria;

namespace NovaTech.Worker.Procesamiento;

/// <summary>Qué hacer con un mensaje después de intentar procesarlo.</summary>
public enum DecisionMensaje
{
    /// <summary>Confirmar: se procesó (o ya estaba procesado) y no hay nada más que hacer.</summary>
    Ack,
    /// <summary>Error transitorio: copiar a la cola de reintento con <c>x-intento</c> + 1 y confirmar el original.</summary>
    Reintentar,
    /// <summary>Error permanente o reintentos agotados: Nack sin reencolar, el broker lo manda a la DLQ.</summary>
    EnviarADlq
}

/// <summary>El evento ya fue procesado por otra entrega que ganó la carrera; se confirma sin repetir nada.</summary>
public sealed class EventoYaProcesadoException : Exception
{
    public EventoYaProcesadoException(Guid eventoId) : base($"El evento {eventoId} ya había sido procesado.") { }
}

/// <summary>
/// Clasificación única de errores del consumidor. Es la única función que decide entre reintentar y descartar,
/// para que el criterio se revise en un solo lugar.
/// </summary>
public static class PoliticaReintentos
{
    // DECISIÓN DEL EQUIPO: cantidad de reintentos antes de la DLQ. Con 3 reintentos y un TTL de 5 s, un mensaje
    // pasa unos 15 s reintentándose: suficiente para un reinicio de SQL Server, corto para la demo.
    public const int MaximoReintentos = 3;

    /// <param name="error">Excepción que produjo el procesamiento.</param>
    /// <param name="intento">Valor de <c>x-intento</c> de la entrega (0 en la primera).</param>
    // DECISIÓN DEL EQUIPO: criterio de clasificación.
    //  - Datos que no se pueden interpretar (JSON roto, campos faltantes, venta inexistente): permanentes → DLQ ya.
    //  - Base de datos, E/S, tiempos agotados: transitorios → reintento, hasta MaximoReintentos.
    //  - Cualquier otro error (desconocido): también se reintenta, acotado; si era un defecto del código, igual termina
    //    en la DLQ tras los reintentos y no se pierde. Se prefiere eso a descartar a la primera algo que quizá era pasajero.
    public static DecisionMensaje Decidir(Exception error, int intento) => error switch
    {
        EventoYaProcesadoException => DecisionMensaje.Ack,
        _ when EsPermanente(error) => DecisionMensaje.EnviarADlq,
        _ when intento >= MaximoReintentos => DecisionMensaje.EnviarADlq,
        _ => DecisionMensaje.Reintentar
    };

    public static bool EsPermanente(Exception error) =>
        error is EventoInvalidoException or JsonException or FormatException or InvalidCastException or ArgumentException;

    /// <summary>Errores que se esperan pasajeros. Solo documenta el criterio; el desconocido se reintenta igual.</summary>
    public static bool EsTransitorio(Exception error) =>
        error is DbUpdateException or DbException or IOException or TimeoutException or TaskCanceledException
        || error.InnerException is DbException or IOException or TimeoutException;
}
