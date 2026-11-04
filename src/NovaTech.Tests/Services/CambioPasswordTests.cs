using Microsoft.EntityFrameworkCore;
using NovaTech.Application.Services;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Entities;
using NovaTech.Infrastructure.Data;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Services;

public class CambioPasswordTests
{
    private const string Actual = "NovaPass2026*";
    private const string Nueva = "OtraClave2026#";
    private readonly PasswordHasher _hasher = new();

    private async Task<(ApplicationDbContext Context, UsuarioService Servicio, Usuario Usuario)> CrearAsync()
    {
        var context = TestDbContextFactory.Create();
        var rol = await TestData.AgregarRolAsync(context, RolesSistema.Vendedor);
        var usuario = new Usuario { NombreCompleto = "Ana", Email = "ana@test.com", PasswordHash = _hasher.HashPassword(Actual), Rol = rol };
        context.Usuarios.Add(usuario);
        await context.SaveChangesAsync();
        return (context, new UsuarioService(context, _hasher), usuario);
    }

    [Fact]
    public async Task TC52_ClaveActualCorrecta_CambiaLaClave()
    {
        var (_, servicio, usuario) = await CrearAsync();

        var r = await servicio.CambiarPasswordAsync(usuario.Id, Actual, Nueva);

        r.Success.Should().BeTrue(r.Message);
        (await servicio.AutenticarAsync("ana@test.com", Nueva)).Should().NotBeNull();
        (await servicio.AutenticarAsync("ana@test.com", Actual)).Should().BeNull();
    }

    [Fact]
    public async Task TC52_ClaveActualIncorrecta_NoCambiaYCuentaComoIntentoFallido()
    {
        var (context, servicio, usuario) = await CrearAsync();

        var r = await servicio.CambiarPasswordAsync(usuario.Id, "Incorrecta2026*", Nueva);

        r.Success.Should().BeFalse();
        (await context.Usuarios.AsNoTracking().SingleAsync()).IntentosFallidos.Should().Be(1);
        (await servicio.AutenticarAsync("ana@test.com", Actual)).Should().NotBeNull();
    }

    [Fact]
    public async Task TC53_ClaveNuevaFueraDePolitica_SeRechaza()
    {
        var (_, servicio, usuario) = await CrearAsync();

        var r = await servicio.CambiarPasswordAsync(usuario.Id, Actual, "corta");

        r.Success.Should().BeFalse();
        (await servicio.AutenticarAsync("ana@test.com", Actual)).Should().NotBeNull();
    }

    [Fact]
    public async Task TC53_ClaveNuevaIgualALaActual_SeRechaza()
    {
        var (_, servicio, usuario) = await CrearAsync();

        var r = await servicio.CambiarPasswordAsync(usuario.Id, Actual, Actual);

        r.Success.Should().BeFalse();
    }

    [Fact]
    public async Task TC54_RestablecerPorAdministrador_CambiaLaClaveYLevantaElBloqueo()
    {
        var (context, servicio, usuario) = await CrearAsync();
        await context.Usuarios.Where(u => u.Id == usuario.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.BloqueadoHastaUtc, DateTime.UtcNow.AddMinutes(10)));
        context.ChangeTracker.Clear();

        var r = await servicio.RestablecerPasswordAsync(usuario.Id, Nueva);

        r.Success.Should().BeTrue(r.Message);
        (await servicio.AutenticarAsync("ana@test.com", Nueva)).Should().NotBeNull();
    }

    [Fact]
    public async Task TC54_RestablecerUsuarioInexistente_SeRechaza()
    {
        var (_, servicio, _) = await CrearAsync();

        (await servicio.RestablecerPasswordAsync(9999, Nueva)).Success.Should().BeFalse();
    }
}
