using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Web.Models;
using NovaTech.Web.Security;

namespace NovaTech.Web.Controllers;

public class AccountController : Controller
{
    public const string MensajeCredencialesInvalidas = "Email o contraseña incorrectos.";

    private readonly IUsuarioService _usuarioService;
    private readonly CodigosAccesoSpa _codigosSpa;
    private readonly IConfiguration _configuracion;
    private readonly ILogger<AccountController> _logger;

    public AccountController(IUsuarioService usuarioService, CodigosAccesoSpa codigosSpa, IConfiguration configuracion, ILogger<AccountController> logger)
    {
        _usuarioService = usuarioService;
        _codigosSpa = codigosSpa;
        _configuracion = configuracion;
        _logger = logger;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectALocal(returnUrl);
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return VistaLogin(model);
        }

        var usuario = await _usuarioService.AutenticarAsync(model.Email, model.Password);
        if (usuario is null)
        {
            _logger.LogWarning("Inicio de sesión fallido para {Email} desde {Ip}.", SinCaracteresDeControl(model.Email), IpCliente());
            ModelState.AddModelError(string.Empty, MensajeCredencialesInvalidas);
            return VistaLogin(model);
        }

        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, SesionUsuario.CrearPrincipal(usuario));
        _logger.LogInformation("Inicio de sesión exitoso del usuario {UsuarioId} desde {Ip}.", usuario.Id, IpCliente());

        return RedirectALocal(model.ReturnUrl);
    }

    /// <summary>
    /// Login único con la SPA: con la sesión de la Web ya iniciada (si no, la cookie lleva primero al login),
    /// emite un código de un solo uso atado al desafío PKCE y vuelve a la SPA integrada o configurada en <c>Spa:Url</c>.
    /// El código va en el fragmento (#) para que no llegue a ningún servidor ni quede en registros.
    /// </summary>
    [HttpGet]
    public IActionResult AutorizarSpa(string? state, string? desafio)
    {
        if (ConfiguracionSpa.UrlPublica(_configuracion) is not { } urlSpa) return NotFound();
        if (!CodigosAccesoSpa.EsEstadoValido(state) || !CodigosAccesoSpa.EsDesafioValido(desafio)) return BadRequest();
        if (SesionUsuario.ObtenerId(User) is not { } id) return Challenge();

        if (_codigosSpa.Emitir(id, desafio!) is not { } codigo)
        {
            _logger.LogWarning("No se emitió el código de acceso a la SPA para el usuario {UsuarioId}: demasiados pendientes.", id);
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        _logger.LogInformation("Código de acceso a la SPA emitido para el usuario {UsuarioId} desde {Ip}.", id, IpCliente());
        Response.Headers.CacheControl = "no-store";
        return Redirect($"{urlSpa}sso#codigo={codigo}&state={state}");
    }

    /// <summary>Confirmación del cierre de sesión. La SPA llega aquí: un GET nunca cierra la sesión (CSRF).</summary>
    [HttpGet]
    public IActionResult Logout() => View();

    [HttpPost]
    [ValidateAntiForgeryToken]
    [ActionName(nameof(Logout))]
    public async Task<IActionResult> LogoutConfirmado()
    {
        var id = SesionUsuario.ObtenerId(User);
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        _logger.LogInformation("Cierre de sesión del usuario {UsuarioId} desde {Ip}.", id, IpCliente());

        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    public IActionResult CambiarPassword() => View(new CambiarPasswordViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CambiarPassword(CambiarPasswordViewModel model)
    {
        if (SesionUsuario.ObtenerId(User) is not { } id) return Challenge();

        if (ModelState.IsValid)
        {
            var (success, message) = await _usuarioService.CambiarPasswordAsync(id, model.PasswordActual, model.PasswordNueva);
            if (success)
            {
                _logger.LogInformation("Cambio de contraseña del usuario {UsuarioId} desde {Ip}.", id, IpCliente());
                TempData["Success"] = message;
                return LocalRedirect("/");
            }

            _logger.LogWarning("Cambio de contraseña rechazado para el usuario {UsuarioId} desde {Ip}.", id, IpCliente());
            ModelState.AddModelError(string.Empty, message);
        }

        return View(new CambiarPasswordViewModel());
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied()
    {
        _logger.LogWarning("Acceso denegado al usuario {UsuarioId} en {Ruta}.", SesionUsuario.ObtenerId(User), SinCaracteresDeControl(HttpContext.Request.Query["ReturnUrl"].ToString()));
        return View();
    }

    private ViewResult VistaLogin(LoginViewModel model)
    {
        model.Password = string.Empty;
        return View(nameof(Login), model);
    }

    private IActionResult RedirectALocal(string? returnUrl) =>
        Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : LocalRedirect("/");

    private string? IpCliente() => HttpContext.Connection.RemoteIpAddress?.ToString();

    private static string SinCaracteresDeControl(string valor) => string.Concat(valor.Where(c => !char.IsControl(c)));
}
