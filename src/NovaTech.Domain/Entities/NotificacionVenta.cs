namespace NovaTech.Domain.Entities;

/// <summary>Correo de confirmación de venta generado por el Worker (simulado como archivo .eml).</summary>
public class NotificacionVenta
{
    public int Id { get; set; }
    public Guid EventoId { get; set; }
    public int VentaId { get; set; }
    public required string ClienteEmail { get; set; }
    public required string Asunto { get; set; }
    /// <summary>Nombre del archivo .eml dentro de la carpeta de correos. Es relativo a propósito: la Web y el Worker
    /// resuelven la carpeta cada uno con su configuración, y nunca se sirve una ruta absoluta leída de la base.</summary>
    public required string RutaArchivo { get; set; }
    public DateTime CreadaEn { get; set; } = DateTime.UtcNow;
}
