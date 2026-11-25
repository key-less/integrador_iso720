using System.Security.Claims;
using NovaTech.Domain.Abstractions;

namespace NovaTech.Web.Security;

/// <summary>Expone el usuario de la solicitud HTTP en curso a las capas inferiores sin acoplarlas a ASP.NET Core.</summary>
public sealed class UsuarioActual : IUsuarioActual
{
    private readonly IHttpContextAccessor _accessor;

    public UsuarioActual(IHttpContextAccessor accessor)
    {
        _accessor = accessor;
    }

    private ClaimsPrincipal? Principal => _accessor.HttpContext?.User;

    // Funciona con la cookie (MVC) y con el JWT de la API. JwtEventosValidacion ya normaliza los claims del token a los
    // tipos de .NET, pero se aceptan también los nombres cortos del JWT (sub, name, role) por si otra vía los deja intactos.
    public int? Id => Principal is { Identity.IsAuthenticated: true } p
        ? SesionUsuario.ObtenerId(p) ?? (int.TryParse(p.FindFirstValue(ClaimsJwt.Id), out var id) ? id : null)
        : null;

    public string? Nombre => Principal is { Identity.IsAuthenticated: true } p ? p.FindFirstValue(ClaimTypes.Name) ?? p.FindFirstValue(ClaimsJwt.Nombre) : null;

    public string? Rol => Principal is { Identity.IsAuthenticated: true } p ? p.FindFirstValue(ClaimTypes.Role) ?? p.FindFirstValue(ClaimsJwt.Rol) : null;

    public string? DireccionIp => _accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
}
