using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace NovaTech.Web.Api;

/// <summary>
/// Respuesta 400 de la API cuando el modelo no es válido: <c>ValidationProblemDetails</c> con título, detalle y
/// mensajes en español. Reemplaza la fábrica por defecto de <c>[ApiController]</c>, que pone el título en inglés.
/// </summary>
public static class ValidacionApi
{
    public const string Titulo = "La solicitud tiene errores de validación";
    public const string Detalle = "Revise los campos indicados en 'errors' y repita la solicitud.";

    /// <summary>Mensaje para errores de lectura del JSON (tipo incorrecto, enum desconocido, sintaxis).</summary>
    public const string MensajeJsonInvalido = "El valor enviado no tiene el formato o el tipo esperado.";

    public static IActionResult CrearRespuesta(ActionContext contexto)
    {
        TraducirErroresDeLectura(contexto.ModelState);

        var fabrica = contexto.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();
        var problema = fabrica.CreateValidationProblemDetails(contexto.HttpContext, contexto.ModelState,
            StatusCodes.Status400BadRequest, Titulo, detail: Detalle, instance: contexto.HttpContext.Request.Path);

        return new BadRequestObjectResult(problema) { ContentTypes = { ProblemasApi.TipoContenido } };
    }

    /// <summary>
    /// Los errores que produce el lector de JSON llegan con el mensaje de System.Text.Json en inglés (o vacío si
    /// <c>AllowInputFormatterExceptionMessages</c> está apagado, como aquí). Se sustituyen por un texto en español
    /// sin detalles internos de .NET. Los errores de validación propios (DataAnnotations) se conservan.
    /// </summary>
    private static void TraducirErroresDeLectura(ModelStateDictionary estado)
    {
        foreach (var entrada in estado.Values)
        {
            var errores = entrada.Errors;
            var deLectura = errores.Where(e => e.Exception is not null || EsMensajeDelLector(e.ErrorMessage)).ToList();
            if (deLectura.Count == 0) continue;

            foreach (var error in deLectura) errores.Remove(error);
            if (!errores.Any(e => e.ErrorMessage == MensajeJsonInvalido)) errores.Add(new ModelError(MensajeJsonInvalido));
        }
    }

    private static bool EsMensajeDelLector(string mensaje) =>
        string.IsNullOrEmpty(mensaje)
        || mensaje.StartsWith("The JSON value", StringComparison.Ordinal)
        || mensaje.StartsWith("The input", StringComparison.Ordinal)
        || mensaje.Contains("Path: $", StringComparison.Ordinal)
        || mensaje.Contains("is an invalid", StringComparison.Ordinal);
}
