using System.ComponentModel.DataAnnotations;
using NovaTech.Application.Validation;

namespace NovaTech.Application.DTOs;

public class CategoriaCreateViewModel
{
    [Display(Name = "Nombre")]
    [Required(ErrorMessage = "El nombre es obligatorio")]
    [StringLength(100, ErrorMessage = "El nombre no puede exceder los 100 caracteres")]
    public string Nombre { get; set; } = string.Empty;

    [Display(Name = "Descripción")]
    [StringLength(500, ErrorMessage = "La descripción no puede exceder los 500 caracteres")]
    public string? Descripcion { get; set; }
}

public class CategoriaEditViewModel : CategoriaCreateViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = MensajesNegocio.VersionRegistroRequerida)]
    public byte[] RowVersion { get; set; } = [];
}

public record CategoriaDetalleDto(
    int Id,
    string Nombre,
    string? Descripcion,
    int CantidadProductos,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

public record CategoriaListItemDto(
    int Id,
    string Nombre,
    string? Descripcion,
    int CantidadProductos,
    bool IsActive
);
