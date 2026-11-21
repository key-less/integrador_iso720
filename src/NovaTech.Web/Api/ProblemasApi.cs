using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace NovaTech.Web.Api;

/// <summary>
/// Respuestas de error de la API en formato RFC 9457 (<c>application/problem+json</c>), con título y detalle en español.
/// Los controladores usan <see cref="Microsoft.AspNetCore.Mvc.Infrastructure.ProblemDetailsFactory"/>; esta clase cubre los
/// lugares donde no hay controlador (eventos de JWT, rate limiting, HTTPS obligatorio, rutas inexistentes, excepciones).
/// </summary>
public static class ProblemasApi
{
    public const string TipoContenido = "application/problem+json";
    public const string PrefijoRuta = "/api";

    /// <summary>Extensión con el código de negocio del rechazo (nombre de <see cref="NovaTech.Application.DTOs.MotivoRechazoVenta"/>).</summary>
    public const string ExtensionCodigo = "codigo";

    public const string ExtensionTraceId = "traceId";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static bool EsRutaApi(HttpContext contexto) => contexto.Request.Path.StartsWithSegments(PrefijoRuta);

    /// <summary>Títulos en español por código de estado. También se aplican al mapeo de errores de los controladores.</summary>
    public static readonly IReadOnlyDictionary<int, string> Titulos = new Dictionary<int, string>
    {
        [StatusCodes.Status400BadRequest] = "Solicitud no válida",
        [StatusCodes.Status401Unauthorized] = "No autenticado",
        [StatusCodes.Status403Forbidden] = "Acceso denegado",
        [StatusCodes.Status404NotFound] = "Recurso no encontrado",
        [StatusCodes.Status405MethodNotAllowed] = "Método no permitido",
        [StatusCodes.Status406NotAcceptable] = "Formato de respuesta no admitido",
        [StatusCodes.Status409Conflict] = "Conflicto de concurrencia",
        [StatusCodes.Status415UnsupportedMediaType] = "Tipo de contenido no admitido",
        [StatusCodes.Status422UnprocessableEntity] = "Regla de negocio incumplida",
        [StatusCodes.Status429TooManyRequests] = "Demasiadas solicitudes",
        [StatusCodes.Status500InternalServerError] = "Error interno del servidor",
        [StatusCodes.Status503ServiceUnavailable] = "Servicio no disponible"
    };

    public static string TituloPara(int status) => Titulos.TryGetValue(status, out var titulo) ? titulo : "Error";

    public static ProblemDetails Crear(HttpContext contexto, int status, string detalle, string? codigo = null)
    {
        var mapeo = contexto.RequestServices.GetService<IOptions<ApiBehaviorOptions>>()?.Value.ClientErrorMapping;
        var problema = new ProblemDetails
        {
            Status = status,
            Title = TituloPara(status),
            Detail = detalle,
            Type = mapeo is not null && mapeo.TryGetValue(status, out var datos) ? datos.Link : null,
            Instance = contexto.Request.Path
        };
        problema.Extensions[ExtensionTraceId] = Activity.Current?.Id ?? contexto.TraceIdentifier;
        if (codigo is not null) problema.Extensions[ExtensionCodigo] = codigo;
        return problema;
    }

    /// <summary>Escribe el problema en la respuesta, salvo que ya haya empezado (en ese caso no hay nada que hacer).</summary>
    public static async Task EscribirAsync(HttpContext contexto, int status, string detalle, string? codigo = null)
    {
        if (contexto.Response.HasStarted) return;

        contexto.Response.StatusCode = status;
        contexto.Response.ContentType = TipoContenido;
        contexto.Response.Headers.CacheControl = "no-store";
        await contexto.Response.WriteAsync(JsonSerializer.Serialize(Crear(contexto, status, detalle, codigo), Json));
    }
}
