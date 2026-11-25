namespace NovaTech.Worker;

/// <summary>Escenarios que el Worker puede forzar para la demostración de reintentos y DLQ.</summary>
public enum ModoSimulacionFallo
{
    /// <summary>Operación normal.</summary>
    Ninguno,
    /// <summary>Cada mensaje falla como si la base estuviera caída: pasa por la cola de reintento y termina en la DLQ.</summary>
    Transitorio,
    /// <summary>Cada mensaje se trata como ilegible: va directo a la DLQ, sin reintentos.</summary>
    Poison
}

/// <summary>Sección <c>Worker</c> de appsettings.</summary>
public sealed class WorkerOptions
{
    public const string Seccion = "Worker";

    /// <summary>Carpeta de los correos simulados (.eml), relativa a la raíz de contenido del Worker.</summary>
    public string CarpetaCorreos { get; set; } = "App_Data/correos";

    /// <summary>Valores válidos: <c>ninguno</c>, <c>transitorio</c>, <c>poison</c> (sin distinguir mayúsculas).</summary>
    public ModoSimulacionFallo SimularFallo { get; set; } = ModoSimulacionFallo.Ninguno;

    /// <summary>Mensajes sin confirmar que el broker entrega a la vez (BasicQos).</summary>
    public ushort Prefetch { get; set; } = 10;

    /// <summary>Nombre con el que se registra el consumidor en <c>MensajesProcesados</c>.</summary>
    public string NombreConsumidor { get; set; } = "NovaTech.Worker.Auditoria";

    /// <summary>Nombre con el que se registra el consumidor de recibos (<c>PagoRegistrado</c>) en <c>MensajesProcesados</c>.</summary>
    public string NombreConsumidorRecibos { get; set; } = "NovaTech.Worker.Recibos";

    public string Remitente { get; set; } = "NovaTech Solutions <facturacion@novatech.com.do>";
}
