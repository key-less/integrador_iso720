using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NovaTech.Application.Interfaces;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Entities;
using NovaTech.Infrastructure.Data;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Integracion;

public sealed partial class NovaTechWebFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Password = "NovaPass2026*";
    public const string AdminEmail = "admin@test.com";
    public const string VendedorEmail = "vendedor@test.com";
    public const string SupervisorEmail = "supervisor@test.com";
    public const string InactivoEmail = "inactivo@test.com";
    public const string NombreVendedor = "Vendedora Prueba";

    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        // Certificado de firma en memoria: las pruebas emiten e-CF reales contra el emisor simulado.
        builder.UseSetting("Ecf:Certificado:GenerarSiFalta", "true");
        builder.ConfigureTestServices(services =>
        {
#if NET10_0_OR_GREATER
            // EF Core 10 registra la configuracion del DbContext tras esta interfaz;
            // en EF Core 8 no existe y basta con quitar DbContextOptions.
            services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
#endif
            services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
            services.RemoveAll<ApplicationDbContext>();

            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite(_connection)
                .Options;
            services.AddScoped<ApplicationDbContext>(_ => new SqliteTestDbContext(options));
        });
    }

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();

        using var scope = Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        await context.Database.EnsureCreatedAsync();

        var administrador = new Rol { Nombre = RolesSistema.Administrador };
        var vendedor = new Rol { Nombre = "Vendedor" };
        var supervisor = new Rol { Nombre = RolesSistema.Supervisor };
        var hash = hasher.HashPassword(Password);

        context.Usuarios.AddRange(
            new Usuario { NombreCompleto = "Admin Prueba", Email = AdminEmail, PasswordHash = hash, Rol = administrador },
            new Usuario { NombreCompleto = "Supervisor Prueba", Email = SupervisorEmail, PasswordHash = hash, Rol = supervisor },
            new Usuario { NombreCompleto = NombreVendedor, Email = VendedorEmail, PasswordHash = hash, Rol = vendedor },
            new Usuario { NombreCompleto = "Inactivo Prueba", Email = InactivoEmail, PasswordHash = hash, Rol = vendedor });
        await context.SaveChangesAsync();

        var inactivo = await context.Usuarios.SingleAsync(u => u.Email == InactivoEmail);
        inactivo.IsActive = false;
        await context.SaveChangesAsync();
    }

    public async Task<Usuario> AgregarVendedorAsync(string email)
    {
        using var scope = Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var rol = await context.Roles.SingleAsync(r => r.Nombre == "Vendedor");

        var usuario = new Usuario { NombreCompleto = "Temporal", Email = email, PasswordHash = hasher.HashPassword(Password), Rol = rol };
        context.Usuarios.Add(usuario);
        await context.SaveChangesAsync();
        return usuario;
    }

    public async Task DesactivarUsuarioAsync(int id)
    {
        using var scope = Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var usuario = await context.Usuarios.SingleAsync(u => u.Id == id);
        usuario.IsActive = false;
        await context.SaveChangesAsync();
    }

    public async Task CambiarRolAsync(int usuarioId, string rolNombre)
    {
        using var scope = Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var usuario = await context.Usuarios.SingleAsync(u => u.Id == usuarioId);
        usuario.RolId = (await context.Roles.SingleAsync(r => r.Nombre == rolNombre)).Id;
        await context.SaveChangesAsync();
    }

    public async Task<int> AgregarRolConUsuarioAsync(string rolNombre, string email)
    {
        using var scope = Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        var rol = new Rol { Nombre = rolNombre };
        context.Usuarios.Add(new Usuario { NombreCompleto = "Temporal", Email = email, PasswordHash = hasher.HashPassword(Password), Rol = rol });
        await context.SaveChangesAsync();
        return rol.Id;
    }

    public async Task DesactivarRolAsync(int rolId)
    {
        using var scope = Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var rol = await context.Roles.SingleAsync(r => r.Id == rolId);
        rol.IsActive = false;
        await context.SaveChangesAsync();
    }

    public async Task<T> EnContextoAsync<T>(Func<ApplicationDbContext, Task<T>> accion)
    {
        using var scope = Services.CreateScope();
        return await accion(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    public async Task<HttpClient> CrearClienteAutenticadoAsync(string email)
    {
        var cliente = CrearCliente();
        var respuesta = await IniciarSesionAsync(cliente, email, Password);
        respuesta.StatusCode.Should().Be(System.Net.HttpStatusCode.Redirect, $"el inicio de sesión de {email} debe funcionar");
        return cliente;
    }

    public static async Task<HttpResponseMessage> EnviarFormularioAsync(HttpClient cliente, string ruta, IDictionary<string, string> campos)
    {
        var token = await ObtenerTokenAntiforgeryAsync(cliente, "/");
        var conToken = new Dictionary<string, string>(campos) { ["__RequestVerificationToken"] = token };
        return await cliente.PostAsync(ruta, new FormUrlEncodedContent(conToken));
    }

    public HttpClient CrearCliente() => CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
        BaseAddress = new Uri("https://localhost")
    });

    public static async Task<string> ObtenerTokenAntiforgeryAsync(HttpClient cliente, string ruta)
    {
        var html = await cliente.GetStringAsync(ruta);
        var coincidencia = TokenAntiforgery().Match(html);
        coincidencia.Success.Should().BeTrue($"la página {ruta} debe incluir un token antiforgery");
        return coincidencia.Groups["token"].Value;
    }

    public static async Task<HttpResponseMessage> IniciarSesionAsync(HttpClient cliente, string email, string password, string? returnUrl = null)
    {
        var token = await ObtenerTokenAntiforgeryAsync(cliente, "/Account/Login");
        var campos = new Dictionary<string, string>
        {
            ["Email"] = email,
            ["Password"] = password,
            ["__RequestVerificationToken"] = token
        };
        if (returnUrl is not null) campos["ReturnUrl"] = returnUrl;

        return await cliente.PostAsync("/Account/Login", new FormUrlEncodedContent(campos));
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"(?<token>[^\"]+)\"")]
    private static partial Regex TokenAntiforgery();
}
