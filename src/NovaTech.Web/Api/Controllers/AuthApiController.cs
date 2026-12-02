using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NovaTech.Application.DTOs;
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
    public const string MensajeCodigoInvalido = "El código de acceso no es válido, venció o ya se usó. Inicie sesión de nuevo.";

    private readonly IUsuarioService _usuarios;
    private readonly JwtEmisorTokens _emisor;
    private readonly CodigosAccesoSpa _codigos;
    private readonly ILogger<AuthApiController> _logger;

    public AuthApiController(IUsuarioService usuarios, JwtEmisorTokens emisor, CodigosAccesoSpa codigos, ILogger<AuthApiController> logger)
    {
        _usuarios = usuarios;
        _emisor = emisor;
        _codigos = codigos;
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

        return RespuestaConToken(usuario);
    }

    /// <summary>Canjea el código del login único por un token de acceso (JWT).</summary>
    /// <remarks>
    /// La SPA no tiene formulario propio: la persona inicia sesión en la Web, que emite un código de un solo uso en
    /// <c>GET /Account/AutorizarSpa</c> atado a un desafío PKCE (S256). Aquí la SPA envía ese código con su verificador.
    /// El código vence a los 60 segundos y se invalida en el primer intento, sea correcto o no.
    ///
    ///     POST /api/auth/intercambio
    ///     { "codigo": "Jx3bW0yq8Zt1mY2kQ7rN4vP6sH9cL5aE0fD8gT2uB1o", "verificador": "dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk" }
    /// </remarks>
    /// <response code="200">Token emitido. Envíelo como <c>Authorization: Bearer &lt;accessToken&gt;</c>.</response>
    /// <response code="400">Faltan el código o el verificador, o el verificador no tiene el formato de PKCE.</response>
    /// <response code="401">Código inexistente, vencido o ya usado, verificador incorrecto o usuario inactivo.</response>
    /// <response code="429">Se superaron las solicitudes de canje por minuto desde esta IP.</response>
    [HttpPost("intercambio")]
    [AllowAnonymous]
    [EnableRateLimiting(ConfiguracionApi.PoliticaIntercambio)]
    [Consumes("application/json")]
    [ProducesResponseType<RespuestaToken>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, ProblemasApi.TipoContenido)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, ProblemasApi.TipoContenido)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, ProblemasApi.TipoContenido)]
    public async Task<IActionResult> Intercambio([FromBody] SolicitudIntercambio solicitud)
    {
        var usuario = _codigos.Canjear(solicitud.Codigo, solicitud.Verificador) is { } id
            ? await _usuarios.ObtenerSesionActivaAsync(id)
            : null;

        if (usuario is null)
        {
            _logger.LogWarning("Canje de código de acceso rechazado desde {Ip}.", HttpContext.Connection.RemoteIpAddress);
            Response.Headers.WWWAuthenticate = "Bearer";
            return Problema(StatusCodes.Status401Unauthorized, MensajeCodigoInvalido);
        }

        return RespuestaConToken(usuario);
    }

    private OkObjectResult RespuestaConToken(UsuarioAutenticadoDto usuario)
    {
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
