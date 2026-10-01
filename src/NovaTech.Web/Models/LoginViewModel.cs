using System.ComponentModel.DataAnnotations;

namespace NovaTech.Web.Models;

public class LoginViewModel
{
    [Required(ErrorMessage = "El email es obligatorio")]
    [StringLength(256)]
    [Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contraseña es obligatoria")]
    [StringLength(128)]
    [DataType(DataType.Password)]
    [Display(Name = "Contraseña")]
    public string Password { get; set; } = string.Empty;

    public string? ReturnUrl { get; set; }
}
