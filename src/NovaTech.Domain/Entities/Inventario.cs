namespace NovaTech.Domain.Entities;

public class Inventario : BaseEntity
{
    public int ProductoId { get; set; }
    public int CantidadStock { get; set; }
    public int CantidadReservada { get; set; }
    public int CantidadDisponible { get; private set; }
    public string? UbicacionAlmacen { get; set; }
    public DateTime UltimaActualizacion { get; set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = [];

    public Producto Producto { get; set; } = null!;
}
