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
    private readonly ILogger<AccountController> _logger;

    public AccountController(IUsuarioService usuarioService, ILogger<AccountController> logger)
    {
        _usuarioService = usuarioService;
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

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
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
