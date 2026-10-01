using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using NovaTech.Application.Validation;

namespace NovaTech.Application.DTOs;

public class ProductoCreateViewModel
{
    [Display(Name = "Categoría")]
    [Required(ErrorMessage = "La categoría es obligatoria")]
    public int CategoriaId { get; set; }

    [Display(Name = "Código SKU")]
    [Required(ErrorMessage = "El código SKU es obligatorio")]
    [StringLength(30, ErrorMessage = "El SKU no puede exceder los 30 caracteres")]
    public string CodigoSKU { get; set; } = string.Empty;

    [Display(Name = "Nombre")]
    [Required(ErrorMessage = "El nombre es obligatorio")]
    [StringLength(120, ErrorMessage = "El nombre no puede exceder los 120 caracteres")]
    public string Nombre { get; set; } = string.Empty;

    [Display(Name = "Descripción")]
    [StringLength(500, ErrorMessage = "La descripción no puede exceder los 500 caracteres")]
    public string? Descripcion { get; set; }

    [Display(Name = "Precio Unitario")]
    [Required(ErrorMessage = "El precio unitario es obligatorio")]
    [Range(0.01, double.MaxValue, ErrorMessage = "El precio unitario debe ser mayor a 0")]
    public decimal PrecioUnitario { get; set; }

    [Display(Name = "Costo Unitario")]
    [Required(ErrorMessage = "El costo unitario es obligatorio")]
    [Range(0.01, double.MaxValue, ErrorMessage = "El costo unitario debe ser mayor a 0")]
    public decimal CostoUnitario { get; set; }

    [Display(Name = "Stock Mínimo")]
    [Range(0, int.MaxValue, ErrorMessage = "El stock mínimo debe ser mayor o igual a 0")]
    public int StockMinimo { get; set; } = 5;

    public SelectList? Categorias { get; set; }
}

public class ProductoEditViewModel : ProductoCreateViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = MensajesNegocio.VersionRegistroRequerida)]
    public byte[] RowVersion { get; set; } = [];
}

public record ProductoListItemDto(
    int Id,
    string CodigoSKU,
    string Nombre,
    string CategoriaNombre,
    decimal PrecioUnitario,
    decimal CostoUnitario,
    int StockActual,
    int StockMinimo,
    bool IsActive
);

public class ProductoFilterViewModel
{
    public const int TamanoPaginaPorDefecto = ConsultaListado.TamanoPaginaPorDefecto;
    public const int TamanoPaginaMaximo = ConsultaListado.TamanoPaginaMaximo;

    [StringLength(ConsultaListado.LongitudBusquedaMaxima)]
    public string? TerminoBusqueda { get; set; }
    public int? CategoriaId { get; set; }
    public decimal? PrecioMinimo { get; set; }
    public decimal? PrecioMaximo { get; set; }
    public bool? SoloConStock { get; set; }
    public FiltroEstado Estado { get; set; } = FiltroEstado.Activos;
    public IEnumerable<ProductoListItemDto> Resultados { get; set; } = new List<ProductoListItemDto>();
    public int PaginaActual { get; set; } = 1;
    public int TamanoPagina { get; set; } = TamanoPaginaPorDefecto;
    public int TotalPaginas { get; set; }
    public int TotalRegistros { get; set; }
    public SelectList? Categorias { get; set; }
}
