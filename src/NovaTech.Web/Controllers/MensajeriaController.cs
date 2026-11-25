using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using NovaTech.Application.Mensajeria;
using NovaTech.Web.Security;

namespace NovaTech.Web.Controllers;

/// <summary>
/// Monitoreo de la mensajería (Parte 3): outbox del productor, eventos procesados por el Worker, correos simulados y
/// resumen diario. Solo para el Administrador: expone identificadores internos y el estado de la integración.
/// </summary>
[Authorize(Policy = PoliticasAutorizacion.AdminOnly)]
public class MensajeriaController : Controller
{
    private readonly IMonitorMensajeriaService _monitor;
    private readonly MensajeriaOptions _opciones;
    private readonly IWebHostEnvironment _entorno;

    public MensajeriaController(IMonitorMensajeriaService monitor, IOptions<MensajeriaOptions> opciones, IWebHostEnvironment entorno)
    {
        _monitor = monitor;
        _opciones = opciones.Value;
        _entorno = entorno;
    }

    public async Task<IActionResult> Index() => View(await _monitor.ObtenerPanelAsync());

    /// <summary>Descarga el .eml de una notificación de venta. Se abre con Outlook, Thunderbird o el Bloc de notas.</summary>
    public async Task<IActionResult> Correo(int id)
    {
        var notificacion = await _monitor.ObtenerNotificacionAsync(id);
        return notificacion is null ? NotFound() : EntregarCorreo(notificacion.RutaArchivo);
    }

    /// <summary>Descarga el .eml del recibo de ingreso de un cobro (evento <c>PagoRegistrado</c>).</summary>
    public async Task<IActionResult> Recibo(int id)
    {
        var notificacion = await _monitor.ObtenerNotificacionPagoAsync(id);
        return notificacion is null ? NotFound() : EntregarCorreo(notificacion.RutaArchivo);
    }

    private IActionResult EntregarCorreo(string rutaArchivo)
    {
        // La base guarda solo el nombre del archivo. Aun así se reduce a nombre (sin carpetas) y se comprueba que
        // la ruta final quede dentro de la carpeta de correos: un valor manipulado no puede leer otro archivo del disco.
        var carpeta = Path.GetFullPath(Path.Combine(_entorno.ContentRootPath, _opciones.CarpetaCorreos));
        var nombre = Path.GetFileName(rutaArchivo);
        var ruta = Path.GetFullPath(Path.Combine(carpeta, nombre));
        var dentro = ruta.StartsWith(carpeta.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(nombre) || !dentro || !System.IO.File.Exists(ruta))
        {
            TempData["Error"] = $"El archivo del correo {nombre} no está en la carpeta {_opciones.CarpetaCorreos}. Revise Mensajeria:CarpetaCorreos.";
            return RedirectToAction(nameof(Index));
        }

        return PhysicalFile(ruta, "message/rfc822", nombre);
    }
}
