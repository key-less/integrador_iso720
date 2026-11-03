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

    public int? Id => Principal is { Identity.IsAuthenticated: true } p ? SesionUsuario.ObtenerId(p) : null;

    public string? Nombre => Principal is { Identity.IsAuthenticated: true } p ? p.FindFirstValue(ClaimTypes.Name) : null;

    public string? Rol => Principal is { Identity.IsAuthenticated: true } p ? p.FindFirstValue(ClaimTypes.Role) : null;

    public string? DireccionIp => _accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
}
