using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NovaTech.Infrastructure.Data;
using NovaTech.Mensajeria;
using NovaTech.Mensajeria.RabbitMq;
using NovaTech.Worker.Correo;
using NovaTech.Worker.Herramientas;
using NovaTech.Worker.Procesamiento;

namespace NovaTech.Worker;

/// <summary>
/// Registro de servicios del Worker. Vive fuera de <c>Program.cs</c> para que las pruebas verifiquen que el
/// contenedor resuelve todo lo que el consumidor necesita, sin arrancar el host ni conectarse a RabbitMQ.
/// </summary>
public static class ServiciosWorker
{
    public const string NombreCliente = "NovaTech.Worker";

    public static IServiceCollection AgregarWorkerNovaTech(this IServiceCollection services, IConfiguration configuracion, string raizContenido)
    {
        services.Configure<WorkerOptions>(configuracion.GetSection(WorkerOptions.Seccion));

        var rabbit = configuracion.GetSection(RabbitMqOptions.Seccion).Get<RabbitMqOptions>() ?? new RabbitMqOptions();
        services.AddSingleton(rabbit);
        services.AddSingleton<IConexionBroker>(_ => new ConexionRabbitMq(rabbit, NombreCliente));
        // Solo lo usan las herramientas de demostración (--publicar-duplicado / --publicar-poison); el consumidor
        // publica sus reintentos en un canal propio.
        services.AddSingleton<IPublicadorMensajes, PublicadorRabbitMq>();

        var cadena = configuracion.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Falta la cadena de conexión 'DefaultConnection' del Worker.");
        // Mismo contexto y misma base que la Web. El Worker no tiene usuario en sesión: firma sus registros con su
        // nombre de consumidor (RegistroAuditoria.UsuarioNombre), así que no se le pasa IUsuarioActual.
        // Sin EnableRetryOnFailure a propósito: el procesador abre una transacción explícita, que la estrategia de
        // reintentos de EF no admite, y además un fallo transitorio de la base no se reintenta dentro del proceso:
        // se clasifica y se manda a la cola de reintento, que es justamente el mecanismo que se quiere demostrar.
        services.AddDbContext<ApplicationDbContext>(o => o.UseSqlServer(cadena)
            .ConfigureWarnings(w => w.Ignore(CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning)));

        services.AddSingleton<IEscritorCorreos>(sp =>
            new EscritorCorreosEml(ResolverCarpeta(raizContenido, sp.GetRequiredService<IOptions<WorkerOptions>>().Value.CarpetaCorreos)));
        services.AddScoped<ProcesadorVentaRealizada>();
        services.AddScoped<ProcesadorPagoRegistrado>();
        services.AddScoped<HerramientaDemo>();
        return services;
    }

    /// <summary>Una ruta relativa se resuelve contra la raíz de contenido del Worker; una absoluta se respeta.</summary>
    public static string ResolverCarpeta(string raizContenido, string carpeta) =>
        Path.GetFullPath(Path.IsPathRooted(carpeta) ? carpeta : Path.Combine(raizContenido, carpeta));
}
