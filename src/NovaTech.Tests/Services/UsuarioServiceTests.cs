using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Services;
using NovaTech.Application.Validation;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Entities;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Services;

public class UsuarioServiceTests
{
    private const string Password = "NovaPass2026*";
    private readonly PasswordHasher _hasher = new();

    private static UsuarioCreateViewModel NuevoUsuario(int rolId, string email, string password = Password) => new()
    {
        NombreCompleto = "Pedro Martinez",
        Email = email,
        Password = password,
        ConfirmPassword = password,
        RolId = rolId
    };

    private static UsuarioEditViewModel EdicionDe(Usuario usuario, int rolId) => new()
    {
        Id = usuario.Id,
        NombreCompleto = usuario.NombreCompleto,
        Email = usuario.Email,
        Telefono = usuario.Telefono,
        RolId = rolId,
        RowVersion = usuario.RowVersion
    };

    [Fact]
    public async Task CreateAsync_EmailUnico_RetornaExito()
    {
        using var context = TestDbContextFactory.Create();
        var rol = await TestData.AgregarRolAsync(context, "Vendedor");
        var sut = new UsuarioService(context, _hasher);

        var result = await sut.CreateAsync(NuevoUsuario(rol.Id, "pedro@test.com"));

        result.Success.Should().BeTrue();
        (await context.Usuarios.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task CreateAsync_EmailDuplicado_RetornaError()
    {
        using var context = TestDbContextFactory.Create();
        var rol = await TestData.AgregarRolAsync(context, "Vendedor");
        await TestData.AgregarUsuarioAsync(context, rol, "juan@test.com");
        var sut = new UsuarioService(context, _hasher);

        var result = await sut.CreateAsync(NuevoUsuario(rol.Id, "juan@test.com"));

        result.Success.Should().BeFalse();
        result.Message.Should().NotBeNullOrWhiteSpace();
        (await context.Usuarios.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task CreateAsync_EmailConMayusculasYEspacios_AlmacenaEmailNormalizado()
    {
        using var context = TestDbContextFactory.Create();
        var rol = await TestData.AgregarRolAsync(context, "Vendedor");
        var sut = new UsuarioService(context, _hasher);

        var result = await sut.CreateAsync(NuevoUsuario(rol.Id, "  Pedro@Test.COM "));

        result.Success.Should().BeTrue();
        (await context.Usuarios.SingleAsync()).Email.Should().Be("pedro@test.com");
    }

    [Fact]
    public async Task CreateAsync_EmailDuplicadoConOtraCapitalizacion_RetornaError()
    {
        using var context = TestDbContextFactory.Create();
        var rol = await TestData.AgregarRolAsync(context, "Vendedor");
        await TestData.AgregarUsuarioAsync(context, rol, "juan@test.com");
        var sut = new UsuarioService(context, _hasher);

        var result = await sut.CreateAsync(NuevoUsuario(rol.Id, "JUAN@Test.com"));

        result.Success.Should().BeFalse();
        (await context.Usuarios.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task UpdateAsync_EmailConMayusculas_AlmacenaEmailNormalizado()
    {
        using var context = TestDbContextFactory.Create();
        var rol = await TestData.AgregarRolAsync(context, "Vendedor");
        var usuario = await TestData.AgregarUsuarioAsync(context, rol, "juan@test.com");
        var sut = new UsuarioService(context, _hasher);
        var edicion = EdicionDe(usuario, rol.Id);
        edicion.Email = " Juan.Nuevo@Test.com";

        var result = await sut.UpdateAsync(usuario.Id, edicion);

        result.Success.Should().BeTrue();
        (await context.Usuarios.AsNoTracking().SingleAsync()).Email.Should().Be("juan.nuevo@test.com");
    }

    [Fact]
    public async Task CreateAsync_EmailDeUsuarioInactivo_RetornaErrorSinExcepcionDeBd()
    {
        using var context = TestDbContextFactory.Create();
        var rol = await TestData.AgregarRolAsync(context, "Vendedor");
        var inactivo = await TestData.AgregarUsuarioAsync(context, rol, "juan@test.com");
        await TestData.DesactivarAsync(context, inactivo);
        var sut = new UsuarioService(context, _hasher);

        var result = await sut.CreateAsync(NuevoUsuario(rol.Id, "juan@test.com"));

        result.Success.Should().BeFalse();
        (await context.Usuarios.IgnoreQueryFilters().CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task CreateAsync_PasswordQueNoCumplePolitica_RetornaErrorYNoPersiste()
    {
        using var context = TestDbContextFactory.Create();
        var rol = await TestData.AgregarRolAsync(context, "Vendedor");
        var sut = new UsuarioService(context, _hasher);

        var result = await sut.CreateAsync(NuevoUsuario(rol.Id, "pedro@test.com", "password"));

        result.Success.Should().BeFalse();
        result.Message.Should().Be(PasswordPolicy.Mensaje);
        (await context.Usuarios.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task TC10_CreateAsync_AlmacenaPasswordComoHashVerificable()
    {
        using var context = TestDbContextFactory.Create();
        var rol = await TestData.AgregarRolAsync(context, "Vendedor");
        var sut = new UsuarioService(context, _hasher);

        var result = await sut.CreateAsync(NuevoUsuario(rol.Id, "ana@test.com"));

        result.Success.Should().BeTrue();
        var usuarioDb = await context.Usuarios.SingleAsync(u => u.Email == "ana@test.com");
        usuarioDb.PasswordHash.Should().NotContain(Password);
        _hasher.VerifyPassword(usuarioDb.PasswordHash, Password).Should().BeTrue();
    }

    [Fact]
    public async Task ToggleStatusAsync_UltimoAdministradorActivo_RetornaErrorYSigueActivo()
    {
        using var context = TestDbContextFactory.Create();
        var rol = await TestData.AgregarRolAsync(context, RolesSistema.Administrador);
        var admin = await TestData.AgregarUsuarioAsync(context, rol, "jefe@empresa.com");
        var sut = new UsuarioService(context, _hasher);

        var result = await sut.ToggleStatusAsync(admin.Id);

        result.Success.Should().BeFalse();
        result.Message.Should().Be(MensajesNegocio.UltimoAdministradorDesactivacion);
        context.ChangeTracker.Clear();
        (await context.Usuarios.SingleAsync(u => u.Id == admin.Id)).IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task ToggleStatusAsync_AdministradorConOtroAdministradorActivo_LoDesactiva()
    {
        using var context = TestDbContextFactory.Create();
        var rol = await TestData.AgregarRolAsync(context, RolesSistema.Administrador);
        var admin = await TestData.AgregarUsuarioAsync(context, rol, "admin@novatech.com");
        await TestData.AgregarUsuarioAsync(context, rol, "otro.admin@novatech.com");
        var sut = new UsuarioService(context, _hasher);

        var result = await sut.ToggleStatusAsync(admin.Id);

        result.Success.Should().BeTrue();
        context.ChangeTracker.Clear();
        (await context.Usuarios.IgnoreQueryFilters().SingleAsync(u => u.Id == admin.Id)).IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task ToggleStatusAsync_RolAdministradorInactivoConOtroAdministradorActivo_LoDesactiva()
    {
        using var context = TestDbContextFactory.Create();
        var rol = await TestData.AgregarRolAsync(context, RolesSistema.Administrador);
        var admin = await TestData.AgregarUsuarioAsync(context, rol, "admin@novatech.com");
        await TestData.AgregarUsuarioAsync(context, rol, "otro.admin@novatech.com");
        await TestData.DesactivarAsync(context, rol);
        context.ChangeTracker.Clear();
        var sut = new UsuarioService(context, _hasher);

        var result = await sut.ToggleStatusAsync(admin.Id);

        result.Success.Should().BeTrue();
        context.ChangeTracker.Clear();
        (await context.Usuarios.IgnoreQueryFilters().SingleAsync(u => u.Id == admin.Id)).IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task ToggleStatusAsync_AdministradorCuyoUnicoParEstaInactivo_RetornaError()
    {
        using var context = TestDbContextFactory.Create();
        var rol = await TestData.AgregarRolAsync(context, RolesSistema.Administrador);
        var admin = await TestData.AgregarUsuarioAsync(context, rol, "jefe@empresa.com");
        var inactivo = await TestData.AgregarUsuarioAsync(context, rol, "ex.admin@empresa.com");
        await TestData.DesactivarAsync(context, inactivo);
        var sut = new UsuarioService(context, _hasher);

        var result = await sut.ToggleStatusAsync(admin.Id);

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task UpdateAsync_QuitarRolAlUltimoAdministrador_RetornaErrorYConservaRol()
    {
        using var context = TestDbContextFactory.Create();
        var adminRol = await TestData.AgregarRolAsync(context, RolesSistema.Administrador);
        var vendedorRol = await TestData.AgregarRolAsync(context, "Vendedor");
        var admin = await TestData.AgregarUsuarioAsync(context, adminRol, "jefe@empresa.com");
        var sut = new UsuarioService(context, _hasher);

        var result = await sut.UpdateAsync(admin.Id, EdicionDe(admin, vendedorRol.Id));

        result.Success.Should().BeFalse();
        result.Message.Should().Be(MensajesNegocio.UltimoAdministradorCambioRol);
        context.ChangeTracker.Clear();
        (await context.Usuarios.SingleAsync(u => u.Id == admin.Id)).RolId.Should().Be(adminRol.Id);
    }

    [Fact]
    public async Task UpdateAsync_CambiarEmailDelUltimoAdministrador_NoPermiteDesactivarlo()
    {
        using var context = TestDbContextFactory.Create();
        var rol = await TestData.AgregarRolAsync(context, RolesSistema.Administrador);
        var admin = await TestData.AgregarUsuarioAsync(context, rol, "admin@novatech.com");
        var sut = new UsuarioService(context, _hasher);
        var edicion = EdicionDe(admin, rol.Id);
        edicion.Email = "otro.correo@novatech.com";

        (await sut.UpdateAsync(admin.Id, edicion)).Success.Should().BeTrue();
        var result = await sut.ToggleStatusAsync(admin.Id);

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task ToggleStatusAsync_UsuarioInactivo_LoReactiva()
    {
        using var context = TestDbContextFactory.Create();
        var rol = await TestData.AgregarRolAsync(context, "Vendedor");
        var usuario = await TestData.AgregarUsuarioAsync(context, rol, "pedro@test.com");
        await TestData.DesactivarAsync(context, usuario);
        context.ChangeTracker.Clear();
        var sut = new UsuarioService(context, _hasher);

        var result = await sut.ToggleStatusAsync(usuario.Id);

        result.Success.Should().BeTrue();
        (await context.Usuarios.SingleAsync()).IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task ListarAsync_SinFiltroEstado_RetornaSoloActivosYTodosIncluyeInactivos()
    {
        using var context = TestDbContextFactory.Create();
        var rol = await TestData.AgregarRolAsync(context, "Vendedor");
        var inactivo = await TestData.AgregarUsuarioAsync(context, rol, "a@test.com");
        await TestData.AgregarUsuarioAsync(context, rol, "b@test.com");
        await TestData.DesactivarAsync(context, inactivo);
        var sut = new UsuarioService(context, _hasher);

        (await sut.ListarAsync(new ConsultaListado { Estado = FiltroEstado.Todos })).Items.Should().HaveCount(2);
        (await sut.ListarAsync(new ConsultaListado())).Items.Should().ContainSingle().Which.Email.Should().Be("b@test.com");
    }

    [Fact]
    public async Task UpdateAsync_ConRowVersionObsoleta_RetornaConflictoYNoModifica()
    {
        using var context = TestDbContextFactory.Create();
        var rol = await TestData.AgregarRolAsync(context, "Vendedor");
        var usuario = await TestData.AgregarUsuarioAsync(context, rol, "pedro@test.com");
        var edicion = EdicionDe(usuario, rol.Id);
        usuario.Telefono = "809-555-9999";
        await context.SaveChangesAsync();
        var sut = new UsuarioService(context, _hasher);
        edicion.NombreCompleto = "Nombre Pisado";

        var result = await sut.UpdateAsync(usuario.Id, edicion);

        result.Success.Should().BeFalse();
        result.Message.Should().Be(MensajesNegocio.ConflictoConcurrencia);
        (await context.Usuarios.AsNoTracking().SingleAsync()).NombreCompleto.Should().Be("Usuario pedro@test.com");
    }
}
