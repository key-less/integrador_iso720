namespace NovaTech.Application.Mensajeria;

/// <summary>Sección <c>Mensajeria</c> de appsettings de la Web (lado productor y pantalla de monitoreo).</summary>
public sealed class MensajeriaOptions
{
    public const string Seccion = "Mensajeria";

    /// <summary>
    /// Enciende el publicador del outbox. Apagado por defecto: si falta la sección, la Web no intenta hablar con un
    /// broker que nadie configuró. En Testing se deja en <c>false</c> explícitamente. Con el publicador apagado los
    /// eventos se siguen grabando en el outbox, así que no se pierden: se publican cuando se encienda.
    /// </summary>
    public bool Habilitada { get; set; }

    /// <summary>Cada cuánto se revisan las filas pendientes cuando todo va bien.</summary>
    public int IntervaloSegundos { get; set; } = 2;

    /// <summary>Filas por lote; si un lote sale lleno se pide el siguiente sin esperar.</summary>
    public int TamanoLote { get; set; } = 50;

    /// <summary>Techo del backoff exponencial cuando el broker está caído.</summary>
    public int BackoffMaximoSegundos { get; set; } = 60;

    /// <summary>Carpeta donde el Worker deja los .eml, relativa a la raíz de contenido de la Web.</summary>
    public string CarpetaCorreos { get; set; } = "../NovaTech.Worker/App_Data/correos";

    /// <summary>Consola de administración de RabbitMQ (enlace de la pantalla Mensajería).</summary>
    public string UrlPanelRabbitMq { get; set; } = "http://localhost:15672";
}
