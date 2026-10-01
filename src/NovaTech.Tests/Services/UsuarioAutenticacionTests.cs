using NovaTech.Application.Interfaces;
using NovaTech.Application.Services;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Entities;
using NovaTech.Infrastructure.Data;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Services;

public class UsuarioAutenticacionTests
{
    private const string Password = "NovaPass2026*";
    private readonly PasswordHasher _hasher = new();

    private async Task<Usuario> AgregarUsuarioConPasswordAsync(ApplicationDbContext context, string rolNombre, string email)
    {
        var rol = await TestData.AgregarRolAsync(context, rolNombre);
        var usuario = new Usuario
        {
            NombreCompleto = "Ana Perez",
            Email = email,
            PasswordHash = _hasher.HashPassword(Password),
            Rol = rol
        };
        context.Usuarios.Add(usuario);
        await context.SaveChangesAsync();
        return usuario;
    }

    [Fact]
    public async Task AutenticarAsync_CredencialesValidas_RetornaUsuarioConRol()
    {
        using var context = TestDbContextFactory.Create();
        var usuario = await AgregarUsuarioConPasswordAsync(context, RolesSistema.Administrador, "ana@test.com");
        var sut = new UsuarioService(context, _hasher);

        var resultado = await sut.AutenticarAsync("ana@test.com", Password);

        resultado.Should().NotBeNull();
        resultado!.Id.Should().Be(usuario.Id);
        resultado.NombreCompleto.Should().Be("Ana Perez");
        resultado.Email.Should().Be("ana@test.com");
        resultado.Rol.Should().Be(RolesSistema.Administrador);
    }

    [Fact]
    public async Task AutenticarAsync_EmailConMayusculasYEspacios_RetornaUsuario()
    {
        using var context = TestDbContextFactory.Create();
        await AgregarUsuarioConPasswordAsync(context, "Vendedor", "ana@test.com");
        var sut = new UsuarioService(context, _hasher);

        var resultado = await sut.AutenticarAsync("  ANA@Test.com ", Password);

        resultado.Should().NotBeNull();
    }

    [Fact]
    public async Task AutenticarAsync_PasswordIncorrecta_RetornaNull()
    {
        using var context = TestDbContextFactory.Create();
        await AgregarUsuarioConPasswordAsync(context, "Vendedor", "ana@test.com");
        var sut = new UsuarioService(context, _hasher);

        var resultado = await sut.AutenticarAsync("ana@test.com", "OtraPass2026*");

        resultado.Should().BeNull();
    }

    [Fact]
    public async Task AutenticarAsync_EmailInexistente_RetornaNullYVerificaHashIgualmente()
    {
        using var context = TestDbContextFactory.Create();
        var hasher = new HasherEspia(_hasher);
        var sut = new UsuarioService(context, hasher);

        var resultado = await sut.AutenticarAsync("nadie@test.com", Password);

        resultado.Should().BeNull();
        hasher.Verificaciones.Should().Be(1);
        hasher.HashesGenerados.Should().Be(0);
    }

    [Fact]
    public async Task AutenticarAsync_UsuarioInactivo_RetornaNull()
    {
        using var context = TestDbContextFactory.Create();
        var usuario = await AgregarUsuarioConPasswordAsync(context, "Vendedor", "ana@test.com");
        await TestData.DesactivarAsync(context, usuario);
        var sut = new UsuarioService(context, _hasher);

        var resultado = await sut.AutenticarAsync("ana@test.com", Password);

        resultado.Should().BeNull();
    }

    [Fact]
    public async Task AutenticarAsync_RolInactivo_RetornaNull()
    {
        using var context = TestDbContextFactory.Create();
        var usuario = await AgregarUsuarioConPasswordAsync(context, "Vendedor", "ana@test.com");
        await TestData.DesactivarAsync(context, usuario.Rol);
        var sut = new UsuarioService(context, _hasher);

        var resultado = await sut.AutenticarAsync("ana@test.com", Password);

        resultado.Should().BeNull();
    }

    [Theory]
    [InlineData("", Password)]
    [InlineData("ana@test.com", "")]
    public async Task AutenticarAsync_DatosVacios_RetornaNull(string email, string password)
    {
        using var context = TestDbContextFactory.Create();
        await AgregarUsuarioConPasswordAsync(context, "Vendedor", "ana@test.com");
        var sut = new UsuarioService(context, _hasher);

        var resultado = await sut.AutenticarAsync(email, password);

        resultado.Should().BeNull();
    }

    [Fact]
    public async Task ObtenerSesionActivaAsync_UsuarioActivo_RetornaDatosVigentes()
    {
        using var context = TestDbContextFactory.Create();
        var usuario = await AgregarUsuarioConPasswordAsync(context, RolesSistema.Administrador, "ana@test.com");
        var sut = new UsuarioService(context, _hasher);

        var resultado = await sut.ObtenerSesionActivaAsync(usuario.Id);

        resultado.Should().NotBeNull();
        resultado!.Rol.Should().Be(RolesSistema.Administrador);
    }

    [Fact]
    public async Task ObtenerSesionActivaAsync_UsuarioDesactivado_RetornaNull()
    {
        using var context = TestDbContextFactory.Create();
        var usuario = await AgregarUsuarioConPasswordAsync(context, "Vendedor", "ana@test.com");
        await TestData.DesactivarAsync(context, usuario);
        var sut = new UsuarioService(context, _hasher);

        var resultado = await sut.ObtenerSesionActivaAsync(usuario.Id);

        resultado.Should().BeNull();
    }

    private sealed class HasherEspia(IPasswordHasher interno) : IPasswordHasher
    {
        public int Verificaciones { get; private set; }

        public int HashesGenerados { get; private set; }

        public string HashSenuelo => interno.HashSenuelo;

        public string HashPassword(string password)
        {
            HashesGenerados++;
            return interno.HashPassword(password);
        }

        public bool VerifyPassword(string hashedPassword, string providedPassword)
        {
            Verificaciones++;
            return interno.VerifyPassword(hashedPassword, providedPassword);
        }
    }
}
