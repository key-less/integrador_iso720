using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NovaTech.Application.Seed;
using NovaTech.Application.Services;
using NovaTech.Domain.Constants;
using NovaTech.Infrastructure.Data;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Seed;

public class AdminSeederTests
{
    private const string Email = "admin@novatech.com";
    private const string Password = "Adm1n!Segura2026";

    private readonly PasswordHasher _hasher = new();
    private readonly ListLogger<AdminSeeder> _logger = new();

    private async Task<(ApplicationDbContext Context, AdminSeeder Sut)> PrepararAsync()
    {
        var context = TestDbContextFactory.Create();
        await DbInitializer.SeedAsync(context);
        return (context, new AdminSeeder(context, _hasher, _logger));
    }

    [Fact]
    public async Task SeedAsync_ConfiguracionValida_CreaAdministradorConHashVerificable()
    {
        var (context, sut) = await PrepararAsync();
        using var _ = context;

        await sut.SeedAsync(new AdminSeedOptions { AdminEmail = Email, AdminPassword = Password });

        var admin = await context.Usuarios.Include(u => u.Rol).SingleAsync();
        admin.Email.Should().Be(Email);
        admin.Rol.Nombre.Should().Be(RolesSistema.Administrador);
        admin.PasswordHash.Should().NotContain(Password);
        _hasher.VerifyPassword(admin.PasswordHash, Password).Should().BeTrue();
    }

    [Fact]
    public async Task SeedAsync_EmailConMayusculas_AlmacenaEmailNormalizado()
    {
        var (context, sut) = await PrepararAsync();
        using var _ = context;

        await sut.SeedAsync(new AdminSeedOptions { AdminEmail = " Admin@NovaTech.com ", AdminPassword = Password });

        (await context.Usuarios.SingleAsync()).Email.Should().Be(Email);
    }

    [Theory]
    [InlineData(null, Password)]
    [InlineData(Email, null)]
    [InlineData("", "")]
    [InlineData("   ", Password)]
    public async Task SeedAsync_SinConfiguracion_NoCreaAdministradorYRegistraAdvertencia(string? email, string? password)
    {
        var (context, sut) = await PrepararAsync();
        using var _ = context;

        await sut.SeedAsync(new AdminSeedOptions { AdminEmail = email, AdminPassword = password });

        (await context.Usuarios.AnyAsync()).Should().BeFalse();
        _logger.Entries.Should().ContainSingle(e => e.Level == LogLevel.Warning)
            .Which.Message.Should().Contain("Seed:AdminEmail").And.Contain("Seed:AdminPassword");
    }

    [Fact]
    public async Task SeedAsync_AdministradorYaExiste_NoLoDuplicaNiCambiaSuPassword()
    {
        var (context, sut) = await PrepararAsync();
        using var _ = context;
        await sut.SeedAsync(new AdminSeedOptions { AdminEmail = Email, AdminPassword = Password });
        var hashOriginal = (await context.Usuarios.SingleAsync()).PasswordHash;

        await sut.SeedAsync(new AdminSeedOptions { AdminEmail = Email, AdminPassword = "OtraClave!2026x" });

        (await context.Usuarios.SingleAsync()).PasswordHash.Should().Be(hashOriginal);
    }

    [Theory]
    [InlineData(Email, "debil")]
    [InlineData("no-es-un-email", Password)]
    public async Task SeedAsync_ConfiguracionInvalida_LanzaSinExponerLaPassword(string email, string password)
    {
        var (context, sut) = await PrepararAsync();
        using var _ = context;

        var sembrar = () => sut.SeedAsync(new AdminSeedOptions { AdminEmail = email, AdminPassword = password });

        (await sembrar.Should().ThrowAsync<InvalidOperationException>())
            .Which.Message.Should().NotContain(password);
        (await context.Usuarios.AnyAsync()).Should().BeFalse();
    }
}
