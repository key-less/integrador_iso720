using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Services;
using NovaTech.Application.Validation;
using NovaTech.Infrastructure.Data;
using NovaTech.Tests.Helpers;
using NovaTech.Web.Controllers;

namespace NovaTech.Tests.Web;

public class EdicionConcurrenteControllerTests
{
    private static T ConTempData<T>(T controller) where T : Controller
    {
        controller.TempData = new TempDataDictionary(new DefaultHttpContext(), new TempDataProviderEnMemoria());
        return controller;
    }

    [Fact]
    public async Task CategoriasEdit_ConRowVersionObsoleta_MuestraDatosActualesConRowVersionVigente()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        var versionObsoleta = categoria.RowVersion;
        categoria.Descripcion = "Editada por otro usuario";
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        var sut = ConTempData(new CategoriasController(new CategoriaService(context)));
        sut.ModelState.SetModelValue(nameof(CategoriaEditViewModel.RowVersion), "obsoleta", "obsoleta");
        sut.ModelState.MarkFieldValid(nameof(CategoriaEditViewModel.RowVersion));
        var enviado = new CategoriaEditViewModel
        {
            Id = categoria.Id,
            Nombre = "Redes LAN",
            Descripcion = "Mi cambio",
            RowVersion = versionObsoleta
        };

        var resultado = await sut.Edit(categoria.Id, enviado);

        var vista = resultado.Should().BeOfType<ViewResult>().Subject;
        var mostrado = vista.Model.Should().BeOfType<CategoriaEditViewModel>().Subject;
        var vigente = await VersionVigenteAsync(context, categoria.Id);
        mostrado.RowVersion.Should().Equal(vigente);
        mostrado.Descripcion.Should().Be("Editada por otro usuario");
        sut.ModelState.ContainsKey(nameof(CategoriaEditViewModel.RowVersion)).Should().BeFalse();
        sut.TempData["Error"].Should().Be(MensajesNegocio.ConflictoConcurrencia);
    }

    [Fact]
    public async Task CategoriasEdit_ReenvioTrasConflicto_GuardaCambios()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        var versionObsoleta = categoria.RowVersion;
        categoria.Descripcion = "Editada por otro usuario";
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        var sut = ConTempData(new CategoriasController(new CategoriaService(context)));
        var conflicto = (ViewResult)await sut.Edit(categoria.Id, new CategoriaEditViewModel
        {
            Id = categoria.Id,
            Nombre = "Redes",
            RowVersion = versionObsoleta
        });
        var recargado = (CategoriaEditViewModel)conflicto.Model!;
        recargado.Descripcion = "Reintento";
        context.ChangeTracker.Clear();

        var resultado = await sut.Edit(categoria.Id, recargado);

        resultado.Should().BeOfType<RedirectToActionResult>();
        (await context.Categorias.AsNoTracking().SingleAsync()).Descripcion.Should().Be("Reintento");
    }

    [Fact]
    public async Task UsuariosEdit_ConRowVersionObsoleta_MuestraDatosActualesYRoles()
    {
        using var context = TestDbContextFactory.Create();
        var rol = await TestData.AgregarRolAsync(context, "Vendedor");
        var usuario = await TestData.AgregarUsuarioAsync(context, rol, "ana@test.com");
        var versionObsoleta = usuario.RowVersion;
        usuario.Telefono = "809-555-0199";
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        var sut = ConTempData(new UsuariosController(new UsuarioService(context, new PasswordHasher()), new RolService(context)));

        var resultado = await sut.Edit(usuario.Id, new UsuarioEditViewModel
        {
            Id = usuario.Id,
            NombreCompleto = "Ana Cambiada",
            Email = "ana@test.com",
            RolId = rol.Id,
            RowVersion = versionObsoleta
        });

        var mostrado = resultado.Should().BeOfType<ViewResult>().Subject.Model
            .Should().BeOfType<UsuarioEditViewModel>().Subject;
        mostrado.RowVersion.Should().Equal((await context.Usuarios.AsNoTracking().SingleAsync()).RowVersion);
        mostrado.Telefono.Should().Be("809-555-0199");
        mostrado.Roles.Should().NotBeNull();
    }

    private static async Task<byte[]> VersionVigenteAsync(ApplicationDbContext context, int id) =>
        (await context.Categorias.AsNoTracking().SingleAsync(c => c.Id == id)).RowVersion;

    private sealed class TempDataProviderEnMemoria : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();

        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
