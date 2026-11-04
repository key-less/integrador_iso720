using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using NovaTech.Application.Validation;

namespace NovaTech.Application.DTOs;

public class UsuarioCreateViewModel
{
    [Display(Name = "Nombre Completo")]
    [Required(ErrorMessage = "El nombre completo es obligatorio")]
    [StringLength(150, ErrorMessage = "El nombre completo no puede exceder los 150 caracteres")]
    public string NombreCompleto { get; set; } = string.Empty;

    [Display(Name = "Correo Electrónico")]
    [Required(ErrorMessage = "El email es obligatorio")]
    [EmailAddress(ErrorMessage = "El email no tiene un formato válido")]
    public string Email { get; set; } = string.Empty;

    [Display(Name = "Contraseña")]
    [Required(ErrorMessage = "La contraseña es obligatoria")]
    [PasswordPolicy]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Confirmar Contraseña")]
    [Required(ErrorMessage = "Debe confirmar la contraseña")]
    [Compare("Password", ErrorMessage = "Las contraseñas no coinciden")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [Display(Name = "Teléfono")]
    [Phone(ErrorMessage = "El teléfono no tiene un formato válido")]
    public string? Telefono { get; set; }

    [Display(Name = "Rol")]
    [Required(ErrorMessage = "El rol es obligatorio")]
    public int RolId { get; set; }

    public SelectList? Roles { get; set; }
}

public class UsuarioEditViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = MensajesNegocio.VersionRegistroRequerida)]
    public byte[] RowVersion { get; set; } = [];

    [Display(Name = "Nombre Completo")]
    [Required(ErrorMessage = "El nombre completo es obligatorio")]
    [StringLength(150, ErrorMessage = "El nombre completo no puede exceder los 150 caracteres")]
    public string NombreCompleto { get; set; } = string.Empty;

    [Display(Name = "Correo Electrónico")]
    [Required(ErrorMessage = "El email es obligatorio")]
    [EmailAddress(ErrorMessage = "El email no tiene un formato válido")]
    public string Email { get; set; } = string.Empty;

    [Display(Name = "Teléfono")]
    [Phone(ErrorMessage = "El teléfono no tiene un formato válido")]
    public string? Telefono { get; set; }

    [Display(Name = "Rol")]
    [Required(ErrorMessage = "El rol es obligatorio")]
    public int RolId { get; set; }

    public SelectList? Roles { get; set; }
}

public class CambiarPasswordViewModel
{
    [Display(Name = "Contraseña actual")]
    [Required(ErrorMessage = "La contraseña actual es obligatoria")]
    public string PasswordActual { get; set; } = string.Empty;

    [Display(Name = "Contraseña nueva")]
    [Required(ErrorMessage = "La contraseña nueva es obligatoria")]
    [PasswordPolicy]
    public string PasswordNueva { get; set; } = string.Empty;

    [Display(Name = "Confirmar contraseña nueva")]
    [Required(ErrorMessage = "Debe confirmar la contraseña")]
    [Compare(nameof(PasswordNueva), ErrorMessage = "Las contraseñas no coinciden")]
    public string ConfirmarPassword { get; set; } = string.Empty;
}

public class RestablecerPasswordViewModel
{
    public int Id { get; set; }

    public string? NombreUsuario { get; set; }

    [Display(Name = "Contraseña nueva")]
    [Required(ErrorMessage = "La contraseña nueva es obligatoria")]
    [PasswordPolicy]
    public string PasswordNueva { get; set; } = string.Empty;

    [Display(Name = "Confirmar contraseña nueva")]
    [Required(ErrorMessage = "Debe confirmar la contraseña")]
    [Compare(nameof(PasswordNueva), ErrorMessage = "Las contraseñas no coinciden")]
    public string ConfirmarPassword { get; set; } = string.Empty;
}

public record UsuarioListItemDto(
    int Id,
    string NombreCompleto,
    string Email,
    string? Telefono,
    string RolNombre,
    bool IsActive
);

public record UsuarioDetalleDto(
    int Id,
    string NombreCompleto,
    string Email,
    string? Telefono,
    string RolNombre,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

public record RolOpcionDto(int Id, string Nombre);

public record UsuarioAutenticadoDto(
    int Id,
    string NombreCompleto,
    string Email,
    string Rol
);
