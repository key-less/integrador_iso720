namespace NovaTech.Domain.Entities;

public class DetalleVenta : BaseEntity
{
    public int VentaId { get; set; }
    public int ProductoId { get; set; }
    public int Cantidad { get; set; }
    public decimal PrecioUnitario { get; set; }
    /// <summary>Porcentaje pactado; se conserva para recalcular la prefactura si el precio de catálogo cambia.</summary>
    public decimal DescuentoPorcentaje { get; set; }
    public decimal Descuento { get; set; }
    public decimal SubTotalLinea { get; set; }

    public Venta Venta { get; set; } = null!;
    public Producto Producto { get; set; } = null!;
}
