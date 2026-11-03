namespace NovaTech.Web.Security;

/// <summary>
/// Agrega encabezados de endurecimiento a cada respuesta (OWASP Secure Headers):
/// evita que el navegador "adivine" tipos MIME, que la app se incruste en marcos ajenos (clickjacking),
/// limita lo que se filtra en el Referer y restringe las APIs del navegador que NovaTech no usa.
/// La Content-Security-Policy solo permite recursos propios y los dos CDN con integridad (SRI) del layout.
/// </summary>
public sealed class EncabezadosSeguridadMiddleware
{
    private const string PoliticaContenido =
        "default-src 'self'; " +
        "script-src 'self' https://code.jquery.com https://cdn.jsdelivr.net https://cdnjs.cloudflare.com; " +
        "style-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net; " +
        "font-src 'self' https://cdn.jsdelivr.net; " +
        "img-src 'self' data:; " +
        "frame-ancestors 'none'; base-uri 'self'; form-action 'self'; object-src 'none'";

    private readonly RequestDelegate _siguiente;

    public EncabezadosSeguridadMiddleware(RequestDelegate siguiente)
    {
        _siguiente = siguiente;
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
            encabezados["Content-Security-Policy"] = PoliticaContenido;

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
