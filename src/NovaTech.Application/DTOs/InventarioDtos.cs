using System.ComponentModel.DataAnnotations;

namespace NovaTech.Application.DTOs;

public enum EstadoExistencia
{
    Normal,
    Bajo,
    Agotado
}

public record InventarioListItemDto(
    int ProductoId,
    string CodigoSKU,
    string Producto,
    string Categoria,
    int CantidadStock,
    int CantidadReservada,
    int CantidadDisponible,
    int StockMinimo,
    string? Ubicacion,
    decimal CostoUnitario,
    EstadoExistencia Estado);

public class InventarioFiltroViewModel
{
    [StringLength(ConsultaListado.LongitudBusquedaMaxima)]
    [Display(Name = "Producto o SKU")]
    public string? Busqueda { get; set; }

    [Display(Name = "Categoría")]
    public int? CategoriaId { get; set; }

    [Display(Name = "Existencia")]
    public EstadoExistencia? Estado { get; set; }

    public int Pagina { get; set; } = 1;
    public int TamanoPagina { get; set; } = ConsultaListado.TamanoPaginaPorDefecto;
}
