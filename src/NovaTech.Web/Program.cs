using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.FileProviders;
using NovaTech.Application.Ecf;
using NovaTech.Application.Interfaces;
using NovaTech.Application.Mensajeria;
using NovaTech.Application.Options;
using NovaTech.Application.Seed;
using NovaTech.Application.Services;
using NovaTech.Domain.Abstractions;
using NovaTech.Domain.Constants;
using NovaTech.Infrastructure.Data;
using NovaTech.Mensajeria;
using NovaTech.Mensajeria.RabbitMq;
using NovaTech.Web.Api;
using NovaTech.Web.Security;
using NovaTech.Web.Validacion;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    MensajesValidacionEspanol.Aplicar(options);
});

builder.Services.AddScoped<ValidacionSesionCookieEvents>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "NovaTech.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
        options.SlidingExpiration = true;
        options.EventsType = typeof(ValidacionSesionCookieEvents);
    });

builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
    .AddPolicy(PoliticasAutorizacion.AdminOnly, policy => policy.RequireRole(RolesSistema.Administrador))
    .AddPoliticasDePermisos();
builder.Services.AddSingleton<IAuthorizationHandler, PermisoHandler>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IUsuarioActual, UsuarioActual>();
builder.Services.Configure<FacturacionOptions>(builder.Configuration.GetSection(FacturacionOptions.Seccion));
builder.Services.Configure<EcfOptions>(builder.Configuration.GetSection(EcfOptions.Seccion));
builder.Services.AddHsts(o => { o.MaxAge = TimeSpan.FromDays(365); o.IncludeSubDomains = true; });

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString)
        // Soft-delete (IsActive) en Cliente/Producto con dependientes de historial (Venta, DetalleVenta,
        // Inventario, CuentaPorCobrar). No se les pone filtro espejo a proposito: una venta o factura
        // no debe desaparecer porque se desactivo el cliente/producto. Las consultas de esos modulos
        // deben usar IgnoreQueryFilters() al hacer Include de Cliente/Producto.
        .ConfigureWarnings(w => w.Ignore(CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning)));

builder.Services.AddScoped<IClienteService, ClienteService>();
builder.Services.AddScoped<IProductoService, ProductoService>();
builder.Services.AddScoped<ICategoriaService, CategoriaService>();
builder.Services.AddScoped<IUsuarioService, UsuarioService>();
builder.Services.AddScoped<IRolService, RolService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<ICatalogoService, CatalogoService>();
builder.Services.AddScoped<IVentaService, VentaService>();
builder.Services.AddScoped<IFacturacionService, FacturacionService>();
// Facturación electrónica (e-CF). El emisor es simulado: para hablar con la DGII real basta registrar otra implementación de IEmisorEcf.
builder.Services.AddSingleton<IProveedorCertificado, ProveedorCertificado>();
builder.Services.AddSingleton<FirmadorXml>();
builder.Services.AddSingleton<IEmisorEcf, EmisorEcfSimulado>();
builder.Services.AddScoped<EmisionService>();
builder.Services.AddScoped<IEmisionService>(sp => sp.GetRequiredService<EmisionService>());
builder.Services.AddScoped<INotaCreditoService, NotaCreditoService>();
builder.Services.AddSingleton<IExportadorFactura, ExportadorFactura>();
builder.Services.AddScoped<IInventarioService, InventarioService>();
builder.Services.AddScoped<IReporteService, ReporteService>();
builder.Services.AddScoped<IEstadoCuentaService, EstadoCuentaService>();
builder.Services.AddScoped<IFormato607Service, Formato607Service>();
builder.Services.AddScoped<ICuadreCajaService, CuadreCajaService>();
builder.Services.AddScoped<ICierreCajaService, CierreCajaService>();
builder.Services.AddScoped<ParametrosSistemaService>();
builder.Services.AddScoped<IAuditoriaService, AuditoriaService>();
builder.Services.AddSingleton<IExportadorReportes, ExportadorReportes>();
builder.Services.AddScoped<IPasswordHasher, PasswordHasher>();
builder.Services.AddScoped<AdminSeeder>();
builder.Services.AddScoped<DatosDemoSeeder>();

// ── API REST (Parte 3) ──
// JWT Bearer (solo /api; la cookie sigue siendo el esquema por defecto), CORS "Spa", rate limiting del login,
// ProblemDetails en español y Swagger. Todo el detalle vive en NovaTech.Web/Api/ConfiguracionApi.cs.
builder.Services.AgregarApiRest(builder.Configuration);
// ── fin API REST (Parte 3) ──

// ── Mensajería (Parte 3) ──
// Outbox transaccional: EmisionService graba VentaRealizada en MensajesSalida dentro de la transacción de emisión y
// PublicadorOutbox la publica en RabbitMQ con publisher confirms. Con Mensajeria:Habilitada = false (valor por
// defecto y el de Testing) el publicador no arranca y los eventos esperan en el outbox sin perderse.
builder.Services.Configure<MensajeriaOptions>(builder.Configuration.GetSection(MensajeriaOptions.Seccion));
var opcionesRabbit = builder.Configuration.GetSection(RabbitMqOptions.Seccion).Get<RabbitMqOptions>() ?? new RabbitMqOptions();
builder.Services.AddSingleton(opcionesRabbit);
// La conexión se abre la primera vez que se publica, no al arrancar: la Web inicia aunque RabbitMQ esté apagado.
builder.Services.AddSingleton<IConexionBroker>(_ => new ConexionRabbitMq(opcionesRabbit, "NovaTech.Web"));
builder.Services.AddSingleton<IPublicadorMensajes, PublicadorRabbitMq>();
builder.Services.AddScoped<IBandejaSalida, BandejaSalida>();
builder.Services.AddScoped<ProcesadorOutbox>();
builder.Services.AddScoped<IMonitorMensajeriaService, MonitorMensajeriaService>();
builder.Services.AddHostedService<PublicadorOutbox>();
// ── fin Mensajería (Parte 3) ──

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();

    // Sin certificado de firma no se puede emitir ningún comprobante: es mejor no arrancar que descubrirlo al facturar.
    if (!app.Environment.IsEnvironment("Testing")) app.Services.GetRequiredService<IProveedorCertificado>().Obtener();
}
else
{
    using var scope = app.Services.CreateScope();
    var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await context.Database.MigrateAsync();
    await DbInitializer.SeedAsync(context);

    var adminSeed = app.Configuration.GetSection(AdminSeedOptions.Seccion).Get<AdminSeedOptions>() ?? new AdminSeedOptions();
    await scope.ServiceProvider.GetRequiredService<AdminSeeder>().SeedAsync(adminSeed);

    // Historial de ventas y usuarios por rol para la demostración; apagado salvo que DatosDemo:Habilitar = true.
    var datosDemo = app.Configuration.GetSection(DatosDemoOptions.Seccion).Get<DatosDemoOptions>() ?? new DatosDemoOptions();
    await scope.ServiceProvider.GetRequiredService<DatosDemoSeeder>().SeedAsync(datosDemo);
}

app.UseMiddleware<EncabezadosSeguridadMiddleware>();
app.UseStatusCodePagesWithReExecute("/Home/Error/{0}");

// ── API REST (Parte 3) ── /api: errores en JSON (nunca la página HTML) y HTTPS obligatorio, sin redirección.
app.UsarProteccionApi();

app.UseHttpsRedirection();
app.UseStaticFiles();

var directorioPuntoVenta = Path.Combine(AppContext.BaseDirectory, "punto-de-venta");
if (Directory.Exists(directorioPuntoVenta))
{
    var archivosPuntoVenta = new PhysicalFileProvider(directorioPuntoVenta);
    app.Lifetime.ApplicationStopped.Register(archivosPuntoVenta.Dispose);
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = archivosPuntoVenta,
        RequestPath = ConfiguracionSpa.RutaIntegrada.TrimEnd('/')
    });
    app.MapFallbackToFile($"{ConfiguracionSpa.RutaIntegrada}{{*ruta:nonfile}}", "index.html",
        new StaticFileOptions { FileProvider = archivosPuntoVenta }).AllowAnonymous();
    app.MapFallback($"{ConfiguracionSpa.RutaIntegrada}{{*ruta}}", () => Results.NotFound()).AllowAnonymous();
}

// ── API REST (Parte 3) ── Swagger UI solo en Development y Testing; va antes de la autorización para ser público.
if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing")) app.UsarDocumentacionApi();

app.UseRouting();

// ── API REST (Parte 3) ── CORS entre UseRouting y UseAuthentication (las preflight no llevan token);
// el rate limiter después de UseRouting porque la política se declara por endpoint (POST /api/auth/token).
// La política se aplica a toda la aplicación porque un preflight OPTIONS /api con un método que el controlador
// no admite cae en el endpoint 405 sintético de ASP.NET (sin metadatos CORS) y la cookie lo redirigía al login.
app.UseCors(ConfiguracionApi.PoliticaCors);
app.Use(async (contexto, siguiente) =>
{
    if (HttpMethods.IsOptions(contexto.Request.Method) && ProblemasApi.EsRutaApi(contexto))
    {
        contexto.Response.StatusCode = StatusCodes.Status204NoContent;
        return;
    }
    await siguiente(contexto);
});
// El fallback es middleware después de Routing/CORS: las rutas API realmente inexistentes dan 404,
// y las rutas conocidas con método equivocado conservan el 405 sintético de ASP.NET.
app.UsarFallbackApi();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}",
    constraints: new { controller = new ControladorNoApiConstraint() });

app.Run();

// Los top-level statements generan 'internal partial class Program'. net8.0 exige que sea
// publica para que WebApplicationFactory<Program> (NovaTech.Tests) pueda referenciarla.
// Patron documentado por Microsoft; en net10.0 es redundante pero no molesta.
public partial class Program;
