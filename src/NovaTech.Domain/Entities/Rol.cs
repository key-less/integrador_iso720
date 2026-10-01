namespace NovaTech.Domain.Entities;

public class Rol : BaseEntity
{
    public required string Nombre { get; set; }
    public string? Descripcion { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public ICollection<Usuario> Usuarios { get; set; } = new HashSet<Usuario>();
}
