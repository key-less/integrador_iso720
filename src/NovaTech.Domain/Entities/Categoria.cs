namespace NovaTech.Domain.Entities;

public class Categoria : BaseEntity
{
    public required string Nombre { get; set; }
    public string? Descripcion { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public ICollection<Producto> Productos { get; set; } = new HashSet<Producto>();
}
