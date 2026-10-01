using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using NovaTech.Application.DTOs;

namespace NovaTech.Web.Security;

public static class SesionUsuario
{
    public static ClaimsPrincipal CrearPrincipal(UsuarioAutenticadoDto usuario)
    {
        var identidad = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, usuario.Id.ToString(CultureInfo.InvariantCulture)),
            new Claim(ClaimTypes.Name, usuario.NombreCompleto),
            new Claim(ClaimTypes.Email, usuario.Email),
            new Claim(ClaimTypes.Role, usuario.Rol)
        ], CookieAuthenticationDefaults.AuthenticationScheme);

        return new ClaimsPrincipal(identidad);
    }

    public static int? ObtenerId(ClaimsPrincipal principal) =>
        int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public static bool DatosVigentes(ClaimsPrincipal principal, UsuarioAutenticadoDto usuario) =>
        principal.FindFirstValue(ClaimTypes.Name) == usuario.NombreCompleto
        && principal.FindFirstValue(ClaimTypes.Email) == usuario.Email;
}
