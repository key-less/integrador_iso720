namespace NovaTech.Mensajeria.RabbitMq;

/// <summary>Sección <c>RabbitMQ</c> de appsettings. Los valores por defecto apuntan al docker-compose de desarrollo.</summary>
public sealed class RabbitMqOptions
{
    public const string Seccion = "RabbitMQ";

    public string Host { get; set; } = "localhost";
    public int Puerto { get; set; } = 5672;
    /// <summary>Las credenciales <c>novatech/novatech</c> del docker-compose son solo para desarrollo; fuera de él se configuran por secreto.</summary>
    public string Usuario { get; set; } = "guest";
    public string Clave { get; set; } = "guest";
    public string VirtualHost { get; set; } = "/";

    /// <summary>Máximo que se espera la confirmación del broker antes de dar la publicación por fallida.</summary>
    public int TiempoConfirmacionSegundos { get; set; } = 10;
}
