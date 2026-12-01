using System.ComponentModel.DataAnnotations;
using NovaTech.Application.Validation;
using NovaTech.Domain.Enums;

namespace NovaTech.Web.Api.Contratos;

/// <summary>
/// Datos para registrar un cliente. Aplica las mismas reglas que el formulario MVC
/// (<see cref="NovaTech.Application.DTOs.ClienteCreateViewModel"/>): documento válido según su tipo, y documento y email únicos.
/// </summary>
public sealed class SolicitudCliente : IValidatableObject
{
    /// <summary><c>RNC</c>, <c>Cedula</c> o <c>Pasaporte</c>.</summary>
    /// <example>RNC</example>
    [Required(ErrorMessage = "El tipo de documento es obligatorio.")]
    public TipoDocumento? TipoDocumento { get; set; }

    /// <summary>RNC de 9 dígitos, cédula de 11 dígitos o número de pasaporte.</summary>
    /// <example>131246753</example>
    [Required(ErrorMessage = "El número de documento es obligatorio.")]
    [StringLength(20, ErrorMessage = "El número de documento no puede exceder los 20 caracteres.")]
    public string? NumeroDocumento { get; set; }

    /// <example>Distribuidora Caribe</example>
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(150, ErrorMessage = "El nombre no puede exceder los 150 caracteres.")]
    public string? Nombre { get; set; }

    /// <example>Distribuidora Caribe, SRL</example>
    [StringLength(150, ErrorMessage = "La razón social no puede exceder los 150 caracteres.")]
    public string? RazonSocial { get; set; }

    /// <example>compras@caribe.com.do</example>
    [Required(ErrorMessage = "El email es obligatorio.")]
    [EmailAddress(ErrorMessage = "El email no tiene un formato válido.")]
    public string? Email { get; set; }

    /// <example>809-555-0110</example>
    [Required(ErrorMessage = "El teléfono es obligatorio.")]
    [Phone(ErrorMessage = "El teléfono no tiene un formato válido.")]
    public string? Telefono { get; set; }

    /// <example>Av. Winston Churchill 1099, Santo Domingo</example>
    [StringLength(250, ErrorMessage = "La dirección no puede exceder los 250 caracteres.")]
    public string? Direccion { get; set; }

    /// <summary>Límite de crédito en pesos dominicanos. Si se omite, 0 (solo ventas de contado).</summary>
    /// <example>250000.00</example>
    [Range(0, 999_999_999_999, ErrorMessage = MensajesNegocio.LimiteCreditoNegativo)]
    public decimal LimiteCredito { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // El convertidor de enums acepta números ("tipoDocumento": 99): se rechaza cualquier valor desconocido.
        if (TipoDocumento is not { } tipo) yield break;
        if (!Enum.IsDefined(tipo))
        {
            yield return new ValidationResult("El tipo de documento debe ser RNC, Cedula o Pasaporte.", [nameof(TipoDocumento)]);
            yield break;
        }

        if (string.IsNullOrWhiteSpace(NumeroDocumento)) yield break;
        if (DocumentoIdentidadValidator.Validar(tipo, NumeroDocumento) is { } error)
        {
            yield return new ValidationResult(error, [nameof(NumeroDocumento)]);
        }
    }
}

/// <summary>
/// Datos para registrar un producto. El producto nace activo y con existencia 0: el stock se carga después con una
/// entrada de inventario, igual que en la pantalla MVC.
/// </summary>
public sealed class SolicitudProducto
{
    /// <summary>Categoría activa a la que pertenece.</summary>
    /// <example>3</example>
    [Required(ErrorMessage = "La categoría es obligatoria.")]
    [Range(1, int.MaxValue, ErrorMessage = "La categoría debe ser un identificador válido.")]
    public int? CategoriaId { get; set; }

    /// <summary>Código SKU único (no se puede cambiar después).</summary>
    /// <example>RAM-DDR5-32</example>
    [Required(ErrorMessage = "El código SKU es obligatorio.")]
    [StringLength(30, ErrorMessage = "El SKU no puede exceder los 30 caracteres.")]
    public string? Sku { get; set; }

    /// <example>Memoria RAM DDR5 32 GB</example>
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(120, ErrorMessage = "El nombre no puede exceder los 120 caracteres.")]
    public string? Nombre { get; set; }

    /// <example>Kit 2x16 GB 5600 MHz</example>
    [StringLength(500, ErrorMessage = "La descripción no puede exceder los 500 caracteres.")]
    public string? Descripcion { get; set; }

    /// <summary>Precio de venta sin ITBIS, en pesos dominicanos. No puede ser menor que el costo.</summary>
    /// <example>8500.00</example>
    [Required(ErrorMessage = "El precio es obligatorio.")]
    [Range(0.01, 999_999_999_999, ErrorMessage = "El precio debe ser mayor a 0.")]
    public decimal? Precio { get; set; }

    /// <summary>Costo unitario. Se guarda pero no se devuelve en las consultas de la API.</summary>
    /// <example>6200.00</example>
    [Required(ErrorMessage = "El costo es obligatorio.")]
    [Range(0.01, 999_999_999_999, ErrorMessage = "El costo debe ser mayor a 0.")]
    public decimal? Costo { get; set; }

    /// <summary>Existencia mínima antes de la alerta de reabastecimiento. Si se omite, 5.</summary>
    /// <example>5</example>
    [Range(0, int.MaxValue, ErrorMessage = "El stock mínimo debe ser mayor o igual a 0.")]
    public int? StockMinimo { get; set; }
}
