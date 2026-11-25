using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using NovaTech.Application.Interfaces;
using NovaTech.Web.Api;

namespace NovaTech.Web.Security;

/// <summary>
/// Eventos del esquema JWT Bearer de la API:
/// <list type="bullet">
/// <item><b>Revocación</b>: un JWT es válido hasta que vence, así que en cada solicitud se consulta la base de datos.
/// Si el usuario se desactivó (o se desactivó su rol), el token deja de servir aunque su firma sea correcta.
/// El rol se toma de la base de datos, no del token: es el mismo criterio que la cookie de las pantallas MVC.</item>
/// <item><b>401 y 403 en JSON</b>: la API nunca redirige al login ni responde HTML; responde ProblemDetails.</item>
/// </list>
/// </summary>
public sealed class JwtEventosValidacion : JwtBearerEvents
{
    public const string MensajeUsuarioRevocado = "El usuario del token está inactivo o ya no existe. Solicite un token nuevo.";

    private readonly IUsuarioService _usuarioService;
    private readonly ILogger<JwtEventosValidacion> _logger;

    public JwtEventosValidacion(IUsuarioService usuarioService, ILogger<JwtEventosValidacion> logger)
    {
        _usuarioService = usuarioService;
        _logger = logger;
    }

    public override async Task TokenValidated(TokenValidatedContext context)
    {
        var sub = context.Principal?.FindFirstValue(ClaimsJwt.Id);
        var usuario = int.TryParse(sub, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            ? await _usuarioService.ObtenerSesionActivaAsync(id)
            : null;

        if (usuario is null)
        {
            _logger.LogWarning("Token de API rechazado para el usuario {UsuarioId}: inactivo o inexistente.", sub);
            context.Fail(MensajeUsuarioRevocado);
            return;
        }

        // Se reconstruye la identidad con los tipos de claim que ya usan PermisoHandler y UsuarioActual.
        var identidad = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, usuario.Id.ToString(CultureInfo.InvariantCulture)),
            new Claim(ClaimTypes.Name, usuario.NombreCompleto),
            new Claim(ClaimTypes.Email, usuario.Email),
            new Claim(ClaimTypes.Role, usuario.Rol)
        ], JwtBearerDefaults.AuthenticationScheme, ClaimTypes.Name, ClaimTypes.Role);

        if (context.Principal?.FindFirstValue("jti") is { } jti) identidad.AddClaim(new Claim("jti", jti));
        context.Principal = new ClaimsPrincipal(identidad);
    }

    public override async Task Challenge(JwtBearerChallengeContext context)
    {
        // Evita la respuesta por defecto (401 vacío) y la reejecución hacia la página de error HTML.
        context.HandleResponse();

        var fallo = context.AuthenticateFailure;
        var detalle = fallo switch
        {
            null => "Se requiere autenticación. Envíe el encabezado 'Authorization: Bearer <token>' obtenido en POST /api/auth/token.",
            SecurityTokenExpiredException => "El token expiró. Solicite uno nuevo en POST /api/auth/token.",
            _ when fallo.Message == MensajeUsuarioRevocado => MensajeUsuarioRevocado,
            _ => "El token no es válido: la firma, el emisor, la audiencia o el formato no coinciden."
        };

        context.Response.Headers.WWWAuthenticate = fallo is null ? "Bearer" : "Bearer error=\"invalid_token\"";
        await ProblemasApi.EscribirAsync(context.HttpContext, StatusCodes.Status401Unauthorized, detalle);
    }

    public override Task Forbidden(ForbiddenContext context) =>
        ProblemasApi.EscribirAsync(context.HttpContext, StatusCodes.Status403Forbidden,
            "Su rol no tiene permiso para realizar esta operación.");
}
