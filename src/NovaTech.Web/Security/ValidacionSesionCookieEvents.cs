using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using NovaTech.Application.Interfaces;

namespace NovaTech.Web.Security;

public sealed class ValidacionSesionCookieEvents : CookieAuthenticationEvents
{
    private readonly IUsuarioService _usuarioService;
    private readonly ILogger<ValidacionSesionCookieEvents> _logger;

    public ValidacionSesionCookieEvents(IUsuarioService usuarioService, ILogger<ValidacionSesionCookieEvents> logger)
    {
        _usuarioService = usuarioService;
        _logger = logger;
    }

    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        if (context.Principal is null) return;

        var id = SesionUsuario.ObtenerId(context.Principal);
        var usuario = id is null ? null : await _usuarioService.ObtenerSesionActivaAsync(id.Value);

        if (usuario is null || !context.Principal.IsInRole(usuario.Rol))
        {
            _logger.LogWarning("Sesión revocada para el usuario {UsuarioId}: usuario inactivo o rol modificado.", id);
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return;
        }

        if (!SesionUsuario.DatosVigentes(context.Principal, usuario))
        {
            context.ReplacePrincipal(SesionUsuario.CrearPrincipal(usuario));
            context.ShouldRenew = true;
        }
    }
}
