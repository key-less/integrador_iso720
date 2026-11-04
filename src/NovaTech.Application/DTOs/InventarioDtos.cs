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

public enum TipoMovimientoInventario
{
    Entrada,
    Salida
}

public class MovimientoInventarioViewModel
{
    public int ProductoId { get; set; }

    [Display(Name = "Tipo de movimiento")]
    public TipoMovimientoInventario Tipo { get; set; } = TipoMovimientoInventario.Entrada;

    [Display(Name = "Cantidad")]
    [Range(1, 100000, ErrorMessage = "La cantidad debe estar entre 1 y 100000")]
    public int Cantidad { get; set; } = 1;

    [Display(Name = "Motivo")]
    [Required(ErrorMessage = "El motivo es obligatorio")]
    [StringLength(200, ErrorMessage = "El motivo no puede exceder los 200 caracteres")]
    public string Motivo { get; set; } = string.Empty;
}

public record ResultadoMovimiento(bool Exito, string Mensaje);

public record MovimientoListItemDto(DateTime FechaUtc, string? Usuario, string Accion, string? Detalle);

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
