namespace NovaTech.Domain.Entities;

/// <summary>Correo con el recibo de ingreso de un cobro, generado por el Worker (simulado como archivo .eml).</summary>
public class NotificacionPago
{
    public int Id { get; set; }
    /// <summary>Evento <c>PagoRegistrado</c> que la originó; es único, así que un evento duplicado no genera dos correos.</summary>
    public Guid EventoId { get; set; }
    public int PagoId { get; set; }
    public required string NumeroRecibo { get; set; }
    public required string ClienteEmail { get; set; }
    public required string Asunto { get; set; }
    /// <summary>Nombre del archivo .eml dentro de la carpeta de correos (relativo, igual que en <see cref="NotificacionVenta"/>).</summary>
    public required string RutaArchivo { get; set; }
    public DateTime CreadaEn { get; set; } = DateTime.UtcNow;
}
