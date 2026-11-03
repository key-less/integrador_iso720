namespace NovaTech.Domain.Entities;

public class Usuario : BaseEntity
{
    public int RolId { get; set; }
    public required string NombreCompleto { get; set; }
    public required string Email { get; set; }
    public required string PasswordHash { get; set; }
    public string? Telefono { get; set; }
    public int IntentosFallidos { get; set; }
    public DateTime? BloqueadoHastaUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public Rol Rol { get; set; } = null!;
    public ICollection<Venta> Ventas { get; set; } = new HashSet<Venta>();
}
