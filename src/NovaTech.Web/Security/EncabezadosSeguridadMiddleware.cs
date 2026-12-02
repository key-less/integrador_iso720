namespace NovaTech.Web.Security;

/// <summary>
/// Agrega encabezados de endurecimiento a cada respuesta (OWASP Secure Headers):
/// evita que el navegador "adivine" tipos MIME, que la app se incruste en marcos ajenos (clickjacking),
/// limita lo que se filtra en el Referer y restringe las APIs del navegador que NovaTech no usa.
/// La Content-Security-Policy solo permite recursos propios y los dos CDN con integridad (SRI) del layout.
/// <c>form-action</c> admite además el origen de la SPA: el POST del login único termina redirigiendo a su
/// <c>/sso</c>, y el navegador aplica esa directiva también a las redirecciones de un formulario.
/// </summary>
public sealed class EncabezadosSeguridadMiddleware
{
    private readonly RequestDelegate _siguiente;
    private readonly string _politicaContenido;

    public EncabezadosSeguridadMiddleware(RequestDelegate siguiente, IConfiguration configuracion)
    {
        _siguiente = siguiente;
        var origenSpa = ConfiguracionSpa.Url(configuracion)?.GetLeftPart(UriPartial.Authority);
        _politicaContenido =
            "default-src 'self'; " +
            "script-src 'self' https://code.jquery.com https://cdn.jsdelivr.net https://cdnjs.cloudflare.com; " +
            "style-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net; " +
            "font-src 'self' https://cdn.jsdelivr.net; " +
            "img-src 'self' data:; " +
            $"frame-ancestors 'none'; base-uri 'self'; form-action 'self'{(origenSpa is null ? "" : " " + origenSpa)}; object-src 'none'";
    }

    public Task InvokeAsync(HttpContext contexto)
    {
        contexto.Response.OnStarting(() =>
        {
            var encabezados = contexto.Response.Headers;
            encabezados["X-Content-Type-Options"] = "nosniff";
            encabezados["X-Frame-Options"] = "DENY";
            encabezados["Referrer-Policy"] = "strict-origin-when-cross-origin";
            encabezados["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";
            encabezados["Content-Security-Policy"] = _politicaContenido;

            // Las páginas autenticadas (facturas, reportes) no deben quedar en cachés compartidas ni en el historial.
            if (contexto.User.Identity?.IsAuthenticated == true && !encabezados.ContainsKey("Cache-Control"))
            {
                encabezados["Cache-Control"] = "no-store";
            }

            return Task.CompletedTask;
        });

        return _siguiente(contexto);
    }
}
