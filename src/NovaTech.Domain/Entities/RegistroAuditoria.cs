namespace NovaTech.Domain.Entities;

/// <summary>Evidencia de auditoría de operaciones críticas (ventas, cobros, exportación de reportes).</summary>
public class RegistroAuditoria
{
    public int Id { get; set; }
    public DateTime FechaUtc { get; set; } = DateTime.UtcNow;
    public int? UsuarioId { get; set; }
    public string? UsuarioNombre { get; set; }
    public required string Accion { get; set; }
    public required string Entidad { get; set; }
    public string? EntidadId { get; set; }
    public string? Detalle { get; set; }
    public string? DireccionIp { get; set; }
}
