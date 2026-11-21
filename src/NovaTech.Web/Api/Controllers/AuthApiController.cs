using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NovaTech.Application.Interfaces;
using NovaTech.Web.Api.Contratos;
using NovaTech.Web.Security;

namespace NovaTech.Web.Api.Controllers;

/// <summary>Emisión de tokens de acceso.</summary>
[Route("api/auth")]
[Tags("Autenticación")]
public sealed class AuthApiController : ApiControllerBase
{
    public const string MensajeCredencialesInvalidas = "Email o contraseña incorrectos.";

    private readonly IUsuarioService _usuarios;
    private readonly JwtEmisorTokens _emisor;
    private readonly ILogger<AuthApiController> _logger;

    public AuthApiController(IUsuarioService usuarios, JwtEmisorTokens emisor, ILogger<AuthApiController> logger)
    {
        _usuarios = usuarios;
        _emisor = emisor;
        _logger = logger;
    }

    /// <summary>Obtiene un token de acceso (JWT) con email y contraseña.</summary>
    /// <remarks>
    /// Aplica las mismas reglas que el inicio de sesión de las pantallas: tras varios intentos fallidos la cuenta se
    /// bloquea unos minutos. La respuesta ante una cuenta bloqueada es la misma que ante una contraseña incorrecta,
    /// para no revelar qué cuentas existen. Además hay un límite de 5 solicitudes por minuto por dirección IP.
    ///
    ///     POST /api/auth/token
    ///     { "email": "admin@novatech.com", "password": "su-contraseña" }
    /// </remarks>
    /// <response code="200">Token emitido. Envíelo como <c>Authorization: Bearer &lt;accessToken&gt;</c>.</response>
    /// <response code="400">Faltan el email o la contraseña, o el email no tiene formato válido.</response>
    /// <response code="401">Credenciales incorrectas, usuario inactivo o cuenta bloqueada temporalmente.</response>
    /// <response code="429">Se superaron las 5 solicitudes por minuto desde esta IP.</response>
    [HttpPost("token")]
    [AllowAnonymous]
    [EnableRateLimiting(ConfiguracionApi.PoliticaLogin)]
    [Consumes("application/json")]
    [ProducesResponseType<RespuestaToken>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, ProblemasApi.TipoContenido)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, ProblemasApi.TipoContenido)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, ProblemasApi.TipoContenido)]
    public async Task<IActionResult> Token([FromBody] SolicitudToken solicitud)
    {
        var usuario = await _usuarios.AutenticarAsync(solicitud.Email, solicitud.Password);
        if (usuario is null)
        {
            // El bloqueo solo se registra en el log (para el administrador); al cliente se le responde igual que siempre.
            var bloqueado = await _usuarios.EstaBloqueadoAsync(solicitud.Email);
            _logger.LogWarning("Solicitud de token rechazada desde {Ip} (cuenta bloqueada: {Bloqueado}).",
                HttpContext.Connection.RemoteIpAddress, bloqueado);
            Response.Headers.WWWAuthenticate = "Bearer";
            return Problema(StatusCodes.Status401Unauthorized, MensajeCredencialesInvalidas);
        }

        var token = _emisor.Emitir(usuario);
        _logger.LogInformation("Token de API emitido para el usuario {UsuarioId} desde {Ip}.", usuario.Id, HttpContext.Connection.RemoteIpAddress);

        // Un token es una credencial: no debe quedar en cachés intermedias.
        Response.Headers.CacheControl = "no-store";
        return Ok(new RespuestaToken
        {
            AccessToken = token.AccessToken,
            ExpiraEn = token.ExpiraEnSegundos,
            Usuario = MapeosApi.AUsuario(usuario)
        });
    }
}
