using System.ComponentModel.DataAnnotations;
using NovaTech.Application.Validation;
using NovaTech.Domain.Enums;

namespace NovaTech.Application.DTOs;

public class ClienteCreateViewModel : IValidatableObject
{
    [Display(Name = "Tipo de Documento")]
    [Required(ErrorMessage = "El tipo de documento es obligatorio")]
    public TipoDocumento? TipoDocumento { get; set; }

    [Display(Name = "Número de Documento")]
    [Required(ErrorMessage = "El número de documento es obligatorio")]
    [StringLength(20, ErrorMessage = "El número de documento no puede exceder los 20 caracteres")]
    public string NumeroDocumento { get; set; } = string.Empty;

    [Display(Name = "Nombre Completo")]
    [Required(ErrorMessage = "El nombre completo es obligatorio")]
    [StringLength(150, ErrorMessage = "El nombre completo no puede exceder los 150 caracteres")]
    public string NombreCompleto { get; set; } = string.Empty;

    [Display(Name = "Razón Social")]
    [StringLength(150, ErrorMessage = "La razón social no puede exceder los 150 caracteres")]
    public string? RazonSocial { get; set; }

    [Display(Name = "Correo Electrónico")]
    [Required(ErrorMessage = "El email es obligatorio")]
    [EmailAddress(ErrorMessage = "El email no tiene un formato válido")]
    public string Email { get; set; } = string.Empty;

    [Display(Name = "Teléfono")]
    [Required(ErrorMessage = "El teléfono es obligatorio")]
    [Phone(ErrorMessage = "El teléfono no tiene un formato válido")]
    public string Telefono { get; set; } = string.Empty;

    [Display(Name = "Dirección")]
    [StringLength(250, ErrorMessage = "La dirección no puede exceder los 250 caracteres")]
    public string? Direccion { get; set; }

    [Display(Name = "Límite de Crédito")]
    [Range(0, double.MaxValue, ErrorMessage = MensajesNegocio.LimiteCreditoNegativo)]
    public decimal LimiteCredito { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (TipoDocumento is not { } tipo) yield break;

        var error = DocumentoIdentidadValidator.Validar(tipo, NumeroDocumento);
        if (error is not null)
        {
            yield return new ValidationResult(error, [nameof(NumeroDocumento)]);
        }
    }
}

public class ClienteEditViewModel : ClienteCreateViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = MensajesNegocio.VersionRegistroRequerida)]
    public byte[] RowVersion { get; set; } = [];
}

public record ClienteListItemDto(
    int Id,
    string NumeroDocumento,
    TipoDocumento TipoDocumento,
    string NombreCompleto,
    string? RazonSocial,
    string Email,
    string Telefono,
    decimal LimiteCredito,
    bool IsActive
);
