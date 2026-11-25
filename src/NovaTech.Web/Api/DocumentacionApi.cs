using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace NovaTech.Web.Api;

/// <summary>
/// Documentación OpenAPI 3 de la API REST con Swashbuckle. El documento se arma con los comentarios XML de los
/// controladores y contratos (resúmenes, <c>&lt;example&gt;</c> y <c>&lt;response code&gt;</c>), así la documentación
/// vive junto al código y no se desactualiza. Solo se publica en Development y Testing (ver <see cref="UsarDocumentacionApi"/>).
/// </summary>
public static class DocumentacionApi
{
    public const string Version = "v1";
    public const string RutaDocumento = "/swagger/v1/swagger.json";
    public const string EsquemaSeguridad = "Bearer";

    public static IServiceCollection AgregarDocumentacionApi(this IServiceCollection services)
    {
        services.AddSwaggerGen(o =>
        {
            o.SwaggerDoc(Version, new OpenApiInfo
            {
                Title = "NovaTech API",
                Version = Version,
                Description =
                    "API REST de NovaTech Solutions: catálogo, clientes, ventas con facturación electrónica (e-CF) y consulta de facturas.\n\n" +
                    "**Autenticación:** obtenga un token en `POST /api/auth/token` y envíelo como `Authorization: Bearer <token>` " +
                    "(botón *Authorize*). El token dura 30 minutos y deja de servir si el usuario se desactiva.\n\n" +
                    "**Errores:** todas las respuestas de error son `application/problem+json` (RFC 9457) con `title` y `detail` en español, " +
                    "`traceId` y, en los rechazos de negocio, `codigo` (por ejemplo `StockInsuficiente`).\n\n" +
                    "**Idempotencia:** `POST /api/ventas` exige una `claveOperacion` (UUID) por venta; si se repite, responde 200 con la venta ya registrada.",
                Contact = new OpenApiContact { Name = "NovaTech Solutions", Email = "facturacion@novatech.com.do" }
            });

            // Solo las rutas /api: las pantallas MVC no forman parte del contrato público.
            o.DocInclusionPredicate((_, api) => api.RelativePath?.StartsWith("api/", StringComparison.OrdinalIgnoreCase) == true);

            var xml = Path.Combine(AppContext.BaseDirectory, $"{Assembly.GetExecutingAssembly().GetName().Name}.xml");
            if (File.Exists(xml)) o.IncludeXmlComments(xml, includeControllerXmlComments: true);

            o.AddSecurityDefinition(EsquemaSeguridad, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Token obtenido en POST /api/auth/token. Escriba solo el token, sin el prefijo 'Bearer'."
            });

            o.OperationFilter<SeguridadOperacionFilter>();
            o.SchemaFilter<EjemploProblemaSchemaFilter>();
            o.SupportNonNullableReferenceTypes();
        });

        return services;
    }

    /// <summary>Swagger UI en /swagger y el documento en <see cref="RutaDocumento"/>. Va antes de la autorización para que sea público.</summary>
    public static IApplicationBuilder UsarDocumentacionApi(this IApplicationBuilder app)
    {
        app.UseSwagger();
        app.UseSwaggerUI(o =>
        {
            o.SwaggerEndpoint(RutaDocumento, "NovaTech API v1");
            o.DocumentTitle = "NovaTech API";
            o.DisplayRequestDuration();
        });
        return app;
    }

    /// <summary>
    /// Marca con el candado (esquema Bearer) solo las operaciones que exigen autenticación, y agrega la descripción
    /// de 401 y 403 con el permiso requerido para que quien consume la API sepa qué rol necesita.
    /// </summary>
    private sealed class SeguridadOperacionFilter : IOperationFilter
    {
        public void Apply(OpenApiOperation operation, OperationFilterContext context)
        {
            var metadatos = context.ApiDescription.ActionDescriptor.EndpointMetadata;
            if (metadatos.OfType<IAllowAnonymous>().Any()) return;

            var autorizaciones = metadatos.OfType<IAuthorizeData>().ToList();
            if (autorizaciones.Count == 0) return;

            operation.Security =
            [
                new OpenApiSecurityRequirement
                {
                    [new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = EsquemaSeguridad } }] = []
                }
            ];

            var permisos = autorizaciones.Select(a => a.Policy).OfType<string>().Distinct().ToList();
            if (permisos.Count > 0)
            {
                var requisito = $"Requiere el permiso {string.Join(" y ", permisos.Select(p => $"`{p}`"))}.";
                operation.Description = string.IsNullOrWhiteSpace(operation.Description) ? requisito : $"{operation.Description}\n\n{requisito}";
            }

            var problema = context.SchemaGenerator.GenerateSchema(typeof(ProblemDetails), context.SchemaRepository);
            AgregarRespuesta(operation, StatusCodes.Status401Unauthorized, "Sin token, o el token está vencido, alterado o pertenece a un usuario desactivado.", problema);
            AgregarRespuesta(operation, StatusCodes.Status403Forbidden, "El token es válido, pero el rol del usuario no tiene el permiso requerido.", problema);
        }

        private static void AgregarRespuesta(OpenApiOperation operation, int status, string descripcion, OpenApiSchema esquema)
        {
            var clave = status.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (operation.Responses.ContainsKey(clave)) return;

            operation.Responses[clave] = new OpenApiResponse
            {
                Description = descripcion,
                Content = { [ProblemasApi.TipoContenido] = new OpenApiMediaType { Schema = esquema } }
            };
        }
    }

    /// <summary>Ejemplos en español de los cuerpos de error, para que Swagger UI no muestre <c>"string"</c> en cada campo.</summary>
    private sealed class EjemploProblemaSchemaFilter : ISchemaFilter
    {
        public void Apply(OpenApiSchema schema, SchemaFilterContext context)
        {
            if (context.Type == typeof(ValidationProblemDetails))
            {
                schema.Example = new OpenApiObject
                {
                    ["type"] = new OpenApiString("https://tools.ietf.org/html/rfc9110#section-15.5.1"),
                    ["title"] = new OpenApiString(ValidacionApi.Titulo),
                    ["status"] = new OpenApiInteger(StatusCodes.Status400BadRequest),
                    ["detail"] = new OpenApiString(ValidacionApi.Detalle),
                    ["errors"] = new OpenApiObject
                    {
                        ["Lineas[0].Cantidad"] = new OpenApiArray { new OpenApiString("La cantidad debe estar entre 1 y 9999.") }
                    },
                    ["traceId"] = new OpenApiString("00-6f1c2b3a4d5e6f708192a3b4c5d6e7f8-1a2b3c4d5e6f7081-00")
                };
            }
            else if (context.Type == typeof(ProblemDetails))
            {
                schema.Example = new OpenApiObject
                {
                    ["type"] = new OpenApiString("https://tools.ietf.org/html/rfc4918#section-11.2"),
                    ["title"] = new OpenApiString(ProblemasApi.TituloPara(StatusCodes.Status422UnprocessableEntity)),
                    ["status"] = new OpenApiInteger(StatusCodes.Status422UnprocessableEntity),
                    ["detail"] = new OpenApiString("Existencia insuficiente de RAM-DDR5-32 - Memoria RAM DDR5 32 GB. La venta no fue registrada."),
                    ["instance"] = new OpenApiString("/api/ventas"),
                    ["codigo"] = new OpenApiString("StockInsuficiente"),
                    ["traceId"] = new OpenApiString("00-6f1c2b3a4d5e6f708192a3b4c5d6e7f8-1a2b3c4d5e6f7081-00")
                };
            }
        }
    }
}
