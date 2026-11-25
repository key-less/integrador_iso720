using System.ComponentModel.DataAnnotations;

namespace NovaTech.Web.Api.Contratos;

/// <summary>Credenciales para obtener un token de acceso.</summary>
public sealed class SolicitudToken
{
    /// <summary>Correo electrónico del usuario.</summary>
    /// <example>admin@novatech.com</example>
    [Required(ErrorMessage = "El email es obligatorio.")]
    [EmailAddress(ErrorMessage = "El email no tiene un formato válido.")]
    [StringLength(150, ErrorMessage = "El email no puede exceder los 150 caracteres.")]
    public string Email { get; set; } = string.Empty;

    /// <summary>Contraseña del usuario.</summary>
    /// <example>su-contraseña</example>
    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [StringLength(128, ErrorMessage = "La contraseña no puede exceder los 128 caracteres.")]
    public string Password { get; set; } = string.Empty;
}

/// <summary>Token de acceso emitido.</summary>
public sealed record RespuestaToken
{
    /// <summary>JWT firmado (HS256). Se envía en el encabezado <c>Authorization: Bearer &lt;token&gt;</c>.</summary>
    /// <example>eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...</example>
    public required string AccessToken { get; init; }

    /// <summary>Siempre <c>Bearer</c>.</summary>
    /// <example>Bearer</example>
    public string TokenType { get; init; } = "Bearer";

    /// <summary>Segundos de vida del token desde su emisión.</summary>
    /// <example>1800</example>
    public int ExpiraEn { get; init; }

    /// <summary>Usuario autenticado y sus permisos vigentes.</summary>
    public required UsuarioApi Usuario { get; init; }
}

/// <summary>Usuario autenticado.</summary>
public sealed record UsuarioApi
{
    /// <example>1</example>
    public int Id { get; init; }

    /// <example>Administrador NovaTech</example>
    public required string Nombre { get; init; }

    /// <example>admin@novatech.com</example>
    public required string Email { get; init; }

    /// <example>Administrador</example>
    public required string Rol { get; init; }

    /// <summary>Permisos que concede el rol (por ejemplo <c>Ventas.Crear</c>). Sirven para mostrar u ocultar opciones; el servidor valida siempre.</summary>
    public required IReadOnlyList<string> Permisos { get; init; }
}
