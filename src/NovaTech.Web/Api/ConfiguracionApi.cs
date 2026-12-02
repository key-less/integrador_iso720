using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using NovaTech.Application.Interfaces;
using NovaTech.Application.Services;
using NovaTech.Web.Security;

namespace NovaTech.Web.Api;

/// <summary>
/// Registro y canalización de la API REST (Parte 3). Todo lo que la API agrega vive aquí para que
/// <c>Program.cs</c> solo tenga un bloque marcado y las pantallas MVC sigan exactamente como estaban:
/// la cookie sigue siendo el esquema por defecto y la API declara el esquema Bearer de forma explícita.
/// </summary>
public static class ConfiguracionApi
{
    public const string PoliticaCors = "Spa";
    public const string PoliticaLogin = "login";
    public const int IntentosLoginPorMinuto = 5;
    public const string PoliticaIntercambio = "intercambio";
    public const int CanjesPorMinuto = 10;
    public const string OrigenSpaPorDefecto = "https://localhost:5173";

    public static IServiceCollection AgregarApiRest(this IServiceCollection services, IConfiguration configuracion)
    {
        // ---- JWT Bearer, solo para /api ------------------------------------------------------------------
        var jwt = JwtOpciones.Cargar(configuracion);
        services.Configure<JwtOpciones>(configuracion.GetSection(JwtOpciones.Seccion));
        services.AddSingleton<JwtEmisorTokens>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<CodigosAccesoSpa>();
        services.AddScoped<JwtEventosValidacion>();
        services.AddScoped<IConsultaApiService, ConsultaApiService>();

        // AddAuthentication() sin argumentos no cambia el esquema por defecto (la cookie, definido en Program.cs).
        services.AddAuthentication()
            .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, o =>
            {
                // Sin el mapeo a las URI largas de WS-Federation: los claims llegan como sub, name, role.
                o.MapInboundClaims = false;
                o.EventsType = typeof(JwtEventosValidacion);
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Emisor,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audiencia,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = jwt.ClaveFirma(),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    // El margen por defecto (5 min) alarga de hecho la vida del token; 30 s cubre relojes desfasados.
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = ClaimsJwt.Nombre,
                    RoleClaimType = ClaimsJwt.Rol
                };
            });

        // ---- JSON: camelCase (por defecto) y enums como texto ----------------------------------------------
        // Las vistas MVC no serializan con estas opciones (Nueva.cshtml usa JsonSerializer directo), así que no les afecta.
        services.Configure<JsonOptions>(o =>
        {
            o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
            // No revelar en el 400 los nombres internos de tipos .NET cuando el JSON no se puede leer.
            o.AllowInputFormatterExceptionMessages = false;
        });
        services.Configure<MvcOptions>(o =>
            o.ModelBindingMessageProvider.SetMissingRequestBodyRequiredValueAccessor(() => "El cuerpo de la solicitud es obligatorio (JSON)."));

        // ---- Errores en ProblemDetails con títulos en español ----------------------------------------------
        services.Configure<ApiBehaviorOptions>(o =>
        {
            foreach (var (status, titulo) in ProblemasApi.Titulos)
            {
                var link = o.ClientErrorMapping.TryGetValue(status, out var previo) ? previo.Link : $"https://httpstatuses.io/{status}";
                o.ClientErrorMapping[status] = new ClientErrorData { Title = titulo, Link = link };
            }

            o.InvalidModelStateResponseFactory = ValidacionApi.CrearRespuesta;
        });

        // ---- CORS: solo los orígenes configurados, solo GET/POST y solo los encabezados que usa la SPA ------
        var origenes = configuracion.GetSection("Cors:OrigenesPermitidos").Get<string[]>() is { Length: > 0 } configurados
            ? configurados
            : [OrigenSpaPorDefecto];
        services.AddCors(o => o.AddPolicy(PoliticaCors, p => p
            .WithOrigins(origenes)
            .WithMethods(HttpMethods.Get, HttpMethods.Post)
            .WithHeaders("Authorization", "Content-Type")
            // La SPA lee Location tras un 201 para navegar a la factura.
            .WithExposedHeaders("Location")
            .SetPreflightMaxAge(TimeSpan.FromMinutes(10))));

        // ---- Rate limiting del login: ventana fija por IP --------------------------------------------------
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy(PoliticaLogin, contexto => RateLimitPartition.GetFixedWindowLimiter(
                contexto.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = IntentosLoginPorMinuto, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            o.AddPolicy(PoliticaIntercambio, contexto => RateLimitPartition.GetFixedWindowLimiter(
                contexto.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = CanjesPorMinuto, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            o.OnRejected = async (contexto, _) =>
            {
                if (contexto.Lease.TryGetMetadata(MetadataName.RetryAfter, out var espera))
                {
                    contexto.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(espera.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);
                }

                var esCanje = contexto.HttpContext.Request.Path.StartsWithSegments("/api/auth/intercambio");
                await ProblemasApi.EscribirAsync(contexto.HttpContext, StatusCodes.Status429TooManyRequests, esCanje
                    ? $"Se superó el límite de {CanjesPorMinuto} canjes de código por minuto. Espere e intente de nuevo."
                    : $"Se superó el límite de {IntentosLoginPorMinuto} solicitudes de token por minuto. Espere e intente de nuevo.");
            };
        });

        services.AgregarDocumentacionApi();
        return services;
    }

    /// <summary>
    /// Va justo después de <c>UseStatusCodePagesWithReExecute</c> y antes de <c>UseHttpsRedirection</c>:
    /// en /api apaga la página de error HTML, convierte las excepciones en ProblemDetails y rechaza HTTP.
    /// </summary>
    public static IApplicationBuilder UsarProteccionApi(this IApplicationBuilder app)
    {
        app.UseWhen(ProblemasApi.EsRutaApi, rama =>
        {
            rama.UseExceptionHandler(new ExceptionHandlerOptions
            {
                ExceptionHandler = contexto => ProblemasApi.EscribirAsync(contexto, StatusCodes.Status500InternalServerError,
                    "Ocurrió un error inesperado. Si persiste, comunique el traceId al administrador.")
            });

            rama.Use(async (contexto, siguiente) =>
            {
                // Un cliente de la API espera JSON: nunca se reejecuta hacia /Home/Error.
                if (contexto.Features.Get<IStatusCodePagesFeature>() is { } paginas) paginas.Enabled = false;

                // Por HTTP no se redirige: el cliente ya habría enviado el token en claro y la redirección lo repetiría.
                if (!contexto.Request.IsHttps)
                {
                    await ProblemasApi.EscribirAsync(contexto, StatusCodes.Status400BadRequest,
                        "La API solo acepta HTTPS. Repita la solicitud con https:// y genere un token nuevo si envió uno por HTTP.");
                    return;
                }

                await siguiente(contexto);

                // El selector de endpoints puede producir 405 sin pasar por MVC; los errores automáticos
                // (405/415) deben conservar el contrato problem+json de la API.
                if (!contexto.Response.HasStarted && contexto.Response.ContentLength is null
                    && contexto.Response.StatusCode is StatusCodes.Status405MethodNotAllowed or StatusCodes.Status415UnsupportedMediaType)
                {
                    var status = contexto.Response.StatusCode;
                    contexto.Response.Clear();
                    await ProblemasApi.EscribirAsync(contexto, status,
                        status == StatusCodes.Status405MethodNotAllowed
                            ? $"El método {contexto.Request.Method} no está permitido para {contexto.Request.Path}."
                            : "El tipo de contenido de la solicitud no está admitido.");
                }
            });
        });

        return app;
    }

    /// <summary>Cualquier ruta /api sin endpoint responde 404 en JSON, sin ocultar el 405 del selector de endpoints.</summary>
    public static IApplicationBuilder UsarFallbackApi(this IApplicationBuilder app)
    {
        app.Use(async (contexto, siguiente) =>
        {
            if (ProblemasApi.EsRutaApi(contexto) && contexto.GetEndpoint() is null)
            {
                await ProblemasApi.EscribirAsync(contexto, StatusCodes.Status404NotFound,
                    $"No existe el recurso {contexto.Request.Method} {contexto.Request.Path}. Consulte la documentación en /swagger.");
                return;
            }

            if (ProblemasApi.EsRutaApi(contexto) && contexto.GetEndpoint() is { } endpoint
                && endpoint.Metadata.GetMetadata<ControllerActionDescriptor>() is null)
            {
                // 405/415 sintéticos no son acciones y no deben activar la política de autenticación MVC/cookie.
                var metadatos = endpoint.Metadata.Concat([new AllowAnonymousAttribute()]);
                contexto.SetEndpoint(new Endpoint(endpoint.RequestDelegate,
                    new EndpointMetadataCollection(metadatos), endpoint.DisplayName));
            }

            await siguiente(contexto);
        });
        return app;
    }
}
