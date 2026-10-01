namespace NovaTech.Domain.Entities;

public class Producto : BaseEntity
{
    public int CategoriaId { get; set; }
    public required string CodigoSKU { get; set; }
    public required string Nombre { get; set; }
    public string? Descripcion { get; set; }
    public decimal PrecioUnitario { get; set; }
    public decimal CostoUnitario { get; set; }
    public int StockMinimo { get; set; } = 5;
    public byte[] RowVersion { get; set; } = [];

    public Categoria Categoria { get; set; } = null!;
    public Inventario? Inventario { get; set; }
    public ICollection<DetalleVenta> DetallesVenta { get; set; } = new HashSet<DetalleVenta>();
}
