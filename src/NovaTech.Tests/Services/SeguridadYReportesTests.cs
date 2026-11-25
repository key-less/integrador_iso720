using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Options;
using NovaTech.Application.Services;
using NovaTech.Application.Validation;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Infrastructure.Data;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Services;

public class MatrizPermisosTests
{
    [Theory]
    [InlineData(RolesSistema.Administrador, Permisos.UsuariosGestionar, true)]
    [InlineData(RolesSistema.Supervisor, Permisos.UsuariosGestionar, false)]
    [InlineData(RolesSistema.Vendedor, Permisos.UsuariosGestionar, false)]
    [InlineData(RolesSistema.Vendedor, Permisos.VentasCrear, true)]
    [InlineData(RolesSistema.Vendedor, Permisos.VentasVerTodas, false)]
    [InlineData(RolesSistema.Vendedor, Permisos.FacturacionCobrar, false)]
    [InlineData(RolesSistema.Vendedor, Permisos.ReporteCuentasPorCobrar, false)]
    [InlineData(RolesSistema.Supervisor, Permisos.VentasVerTodas, true)]
    [InlineData(RolesSistema.Supervisor, Permisos.FacturacionCobrar, true)]
    [InlineData(RolesSistema.Supervisor, Permisos.ClientesDesactivar, false)]
    [InlineData(RolesSistema.Administrador, Permisos.ReporteFiscal, true)]
    [InlineData(RolesSistema.Supervisor, Permisos.ReporteFiscal, true)]
    [InlineData(RolesSistema.Facturacion, Permisos.ReporteFiscal, true)]
    [InlineData(RolesSistema.Vendedor, Permisos.ReporteFiscal, false)]
    [InlineData(RolesSistema.Almacen, Permisos.ReporteFiscal, false)]
    [InlineData(RolesSistema.Facturacion, Permisos.FacturacionCobrar, true)]
    [InlineData(RolesSistema.Facturacion, Permisos.ReporteCuentasPorCobrar, true)]
    [InlineData("RolInventado", Permisos.ClientesVer, false)]
    [InlineData(null, Permisos.ClientesVer, false)]
    public void Matriz_ConcedeSoloLoDefinido(string? rol, string permiso, bool esperado) =>
        MatrizPermisos.Tiene(rol, permiso).Should().Be(esperado);

    [Fact]
    public void Administrador_TieneTodosLosPermisos() =>
        Permisos.Todos.Should().OnlyContain(p => MatrizPermisos.Tiene(RolesSistema.Administrador, p));

    [Fact]
    public void TodoPermisoDeLaMatrizExisteEnElCatalogo()
    {
        foreach (var rol in MatrizPermisos.RolesConocidos)
            MatrizPermisos.PermisosDe(rol).Should().BeSubsetOf(Permisos.Todos);
    }
}

public class BloqueoDeCuentaTests
{
    private static async Task<(ApplicationDbContext Ctx, UsuarioService Servicio)> CrearAsync()
    {
        var ctx = TestDbContextFactory.Create();
        var hasher = new PasswordHasher();
        var rol = await TestData.AgregarRolAsync(ctx, RolesSistema.Vendedor);
        ctx.Usuarios.Add(new Usuario { NombreCompleto = "U", Email = "u@test.com", PasswordHash = hasher.HashPassword("Correcta#2026x"), Rol = rol });
        await ctx.SaveChangesAsync();
        return (ctx, new UsuarioService(ctx, hasher));
    }

    [Fact]
    public async Task CincoIntentosFallidos_BloqueanLaCuenta_AunConClaveCorrecta()
    {
        var (_, servicio) = await CrearAsync();

        for (var i = 0; i < PoliticaBloqueo.MaximoIntentos; i++)
            (await servicio.AutenticarAsync("u@test.com", "mala")).Should().BeNull();

        (await servicio.EstaBloqueadoAsync("u@test.com")).Should().BeTrue();
        (await servicio.AutenticarAsync("u@test.com", "Correcta#2026x")).Should().BeNull();
    }

    [Fact]
    public async Task InicioCorrecto_ReiniciaElContador()
    {
        var (ctx, servicio) = await CrearAsync();
        await servicio.AutenticarAsync("u@test.com", "mala");
        await servicio.AutenticarAsync("u@test.com", "mala");

        (await servicio.AutenticarAsync("u@test.com", "Correcta#2026x")).Should().NotBeNull();

        (await ctx.Usuarios.AsNoTracking().SingleAsync()).IntentosFallidos.Should().Be(0);
    }

    [Fact]
    public async Task Desbloquear_PermiteIniciarSesionDeNuevo()
    {
        var (ctx, servicio) = await CrearAsync();
        for (var i = 0; i < PoliticaBloqueo.MaximoIntentos; i++) await servicio.AutenticarAsync("u@test.com", "mala");
        var id = (await ctx.Usuarios.AsNoTracking().SingleAsync()).Id;

        (await servicio.DesbloquearAsync(id)).Success.Should().BeTrue();

        (await servicio.AutenticarAsync("u@test.com", "Correcta#2026x")).Should().NotBeNull();
    }

    [Fact]
    public async Task BloqueoExpirado_YaNoImpideElAcceso()
    {
        var (ctx, servicio) = await CrearAsync();
        var pasado = DateTime.UtcNow.AddMinutes(-1);
        await ctx.Usuarios.ExecuteUpdateAsync(s => s.SetProperty(u => u.BloqueadoHastaUtc, (DateTime?)pasado));

        (await servicio.AutenticarAsync("u@test.com", "Correcta#2026x")).Should().NotBeNull();
    }
}

public class ReportesYExportacionTests
{
    private sealed record Datos(ApplicationDbContext Ctx, ReporteService Reportes, VentaService Ventas, Cliente C1, Cliente C2, Producto P1, Producto P2);

    private static async Task<Datos> CrearAsync(string rol = RolesSistema.Supervisor)
    {
        var ctx = TestDbContextFactory.Create();
        var cat = await TestData.AgregarCategoriaAsync(ctx, "Redes");
        var rolE = await TestData.AgregarRolAsync(ctx, rol);
        var usuario = await TestData.AgregarUsuarioAsync(ctx, rolE, "s@test.com");
        var p1 = new Producto { CategoriaId = cat.Id, CodigoSKU = "P-1", Nombre = "Switch", PrecioUnitario = 100m, CostoUnitario = 50m, Inventario = new Inventario { CantidadStock = 100 } };
        var p2 = new Producto { CategoriaId = cat.Id, CodigoSKU = "P-2", Nombre = "Router", PrecioUnitario = 200m, CostoUnitario = 90m, Inventario = new Inventario { CantidadStock = 100 } };
        var c1 = new Cliente { NumeroDocumento = "130000001", TipoDocumento = TipoDocumento.RNC, NombreCompleto = "Alfa", Email = "a@t.com", Telefono = "1", LimiteCredito = 1_000_000m };
        var c2 = new Cliente { NumeroDocumento = "130000018", TipoDocumento = TipoDocumento.RNC, NombreCompleto = "Beta", Email = "b@t.com", Telefono = "2", LimiteCredito = 1_000_000m };
        ctx.AddRange(p1, p2, c1, c2);
        await ctx.SaveChangesAsync();

        var actor = new UsuarioActualFalso { Id = usuario.Id, Nombre = "Sup", Rol = rol };
        var ventas = ServiciosPrueba.Ventas(ctx, actor);
        return new Datos(ctx, new ReporteService(ctx, actor), ventas, c1, c2, p1, p2);
    }

    private static Task<ResultadoVenta> Vender(Datos d, Cliente c, Producto p, int cant, MetodoPago pago = MetodoPago.Efectivo) =>
        d.Ventas.RegistrarAsync(new VentaCreateViewModel { ClienteId = c.Id, MetodoPago = pago, Lineas = [new VentaLineaViewModel { ProductoId = p.Id, Cantidad = cant }] });

    [Fact]
    public async Task VentasPorPeriodo_AgrupaPorClienteConSubtotalesYTotalGeneral()
    {
        var d = await CrearAsync();
        await Vender(d, d.C1, d.P1, 1);   // 118
        await Vender(d, d.C1, d.P2, 1);   // 236
        await Vender(d, d.C2, d.P1, 2);   // 236

        var r = await d.Reportes.VentasPorPeriodoAsync(new ReporteVentasFiltro());

        r.Grupos.Select(g => g.Titulo).Should().Equal("Alfa", "Beta");
        r.Grupos[0].Subtotales![9].Should().Be(354m);
        r.Grupos[1].Subtotales![9].Should().Be(236m);
        r.TotalGeneral![9].Should().Be(590m);
        r.TotalFilas.Should().Be(3);
    }

    [Fact]
    public async Task VentasPorPeriodo_FiltraPorClienteYProducto()
    {
        var d = await CrearAsync();
        await Vender(d, d.C1, d.P1, 1);
        await Vender(d, d.C2, d.P2, 1);

        var porCliente = await d.Reportes.VentasPorPeriodoAsync(new ReporteVentasFiltro { ClienteId = d.C2.Id });
        var porProducto = await d.Reportes.VentasPorPeriodoAsync(new ReporteVentasFiltro { ProductoId = d.P1.Id });

        porCliente.TotalFilas.Should().Be(1);
        porProducto.TotalFilas.Should().Be(1);
        porCliente.Filtros.Should().Contain(f => f.Etiqueta == "Cliente" && f.Valor == "Beta");
    }

    [Fact]
    public async Task VentasPorPeriodo_FueraDelRango_NoDevuelveFilas()
    {
        var d = await CrearAsync();
        await Vender(d, d.C1, d.P1, 1);

        var r = await d.Reportes.VentasPorPeriodoAsync(new ReporteVentasFiltro { Desde = new DateOnly(2020, 1, 1), Hasta = new DateOnly(2020, 1, 31) });

        r.TotalFilas.Should().Be(0);
    }

    [Fact]
    public async Task Vendedor_SoloVeSusVentasEnElReporte()
    {
        var d = await CrearAsync(RolesSistema.Vendedor);
        await Vender(d, d.C1, d.P1, 1);
        var otro = new ReporteService(d.Ctx, new UsuarioActualFalso { Id = 777, Nombre = "Otro", Rol = RolesSistema.Vendedor });

        (await d.Reportes.VentasPorPeriodoAsync(new ReporteVentasFiltro())).TotalFilas.Should().Be(1);
        var ajeno = await otro.VentasPorPeriodoAsync(new ReporteVentasFiltro());
        ajeno.TotalFilas.Should().Be(0);
        ajeno.Alcance.Should().Contain("Otro");
    }

    [Fact]
    public async Task ProductosMasVendidos_OrdenaPorUnidadesYRespetaTop()
    {
        var d = await CrearAsync();
        await Vender(d, d.C1, d.P1, 5);
        await Vender(d, d.C1, d.P2, 2);

        var r = await d.Reportes.ProductosMasVendidosAsync(new ReporteProductosVendidosFiltro { Top = 1 });

        r.TotalFilas.Should().Be(1);
        r.Grupos[0].Filas[0][1].Should().Be("P-1");
        r.Grupos[0].Filas[0][4].Should().Be(5);
    }

    [Fact]
    public async Task CuentasPorCobrar_AgrupaPorClienteYDerivaVencidas()
    {
        var d = await CrearAsync();
        await Vender(d, d.C1, d.P1, 1, MetodoPago.Credito);
        await Vender(d, d.C1, d.P2, 1, MetodoPago.Efectivo);
        var vencida = HoraDominicana.Hoy().AddDays(-10);
        await d.Ctx.CuentasPorCobrar.ExecuteUpdateAsync(s => s.SetProperty(c => c.FechaVencimiento, vencida));

        var r = await d.Reportes.CuentasPorCobrarAsync(new ReporteCuentasPorCobrarFiltro());
        var soloVencidas = await d.Reportes.CuentasPorCobrarAsync(new ReporteCuentasPorCobrarFiltro { Estado = EstadoCuenta.Vencida });
        var alDia = await d.Reportes.CuentasPorCobrarAsync(new ReporteCuentasPorCobrarFiltro { Estado = EstadoCuenta.AlDia });

        r.TotalFilas.Should().Be(1);
        r.Grupos[0].Filas[0][4].Should().Be(10);
        r.Grupos[0].Filas[0][7].Should().Be("Vencida");
        soloVencidas.TotalFilas.Should().Be(1);
        alDia.TotalFilas.Should().Be(0);
    }

    [Fact]
    public async Task InventarioDisponible_ValorizaACostoYFiltraPorExistencia()
    {
        var d = await CrearAsync();
        await d.Ctx.Inventarios.Where(i => i.ProductoId == d.P2.Id).ExecuteUpdateAsync(s => s.SetProperty(i => i.CantidadStock, 0));

        var todo = await d.Reportes.InventarioDisponibleAsync(new ReporteInventarioFiltro());
        var agotados = await d.Reportes.InventarioDisponibleAsync(new ReporteInventarioFiltro { Estado = EstadoExistencia.Agotado });

        todo.TotalGeneral![5].Should().Be(5000m);   // 100 x 50 + 0 x 90
        agotados.TotalFilas.Should().Be(1);
    }

    [Fact]
    public void RangoMayorAUnAnio_NoEsValido()
    {
        var filtro = new ReporteVentasFiltro { Desde = new DateOnly(2025, 1, 1), Hasta = new DateOnly(2026, 6, 1) };

        var errores = filtro.Validate(new System.ComponentModel.DataAnnotations.ValidationContext(filtro)).ToList();

        errores.Should().ContainSingle();
    }

    [Fact]
    public async Task ExportarPdf_GeneraUnPdfValido()
    {
        var d = await CrearAsync();
        await Vender(d, d.C1, d.P1, 1);
        var reporte = await d.Reportes.VentasPorPeriodoAsync(new ReporteVentasFiltro());

        var bytes = new ExportadorReportes().ExportarPdf(reporte);

        System.Text.Encoding.ASCII.GetString(bytes, 0, 5).Should().Be("%PDF-");
        bytes.Length.Should().BeGreaterThan(1000);
    }

    [Fact]
    public async Task ExportarExcel_ConservaTiposYTotales()
    {
        var d = await CrearAsync();
        await Vender(d, d.C1, d.P1, 1);
        var reporte = await d.Reportes.VentasPorPeriodoAsync(new ReporteVentasFiltro());

        using var libro = new XLWorkbook(new MemoryStream(new ExportadorReportes().ExportarExcel(reporte)));
        var hoja = libro.Worksheet(1);
        var totales = hoja.CellsUsed().Where(c => c.Value.IsNumber && c.GetDouble() == 118d).ToList();

        totales.Should().NotBeEmpty("el total de la venta debe quedar como número, no como texto");
    }

    [Theory]
    [InlineData("=1+1")]
    [InlineData("+SUM(A1)")]
    [InlineData("@cmd")]
    [InlineData("-2+3")]
    public void ExportarExcel_NoEjecutaFormulasDeDatosDelUsuario(string peligroso)
    {
        var reporte = new ReporteTabular
        {
            Titulo = "Prueba",
            GeneradoEnUtc = DateTime.UtcNow,
            GeneradoPor = "t",
            Filtros = [],
            Columnas = [new ColumnaReporte("Cliente")],
            Grupos = [new GrupoReporte(null, [[peligroso]], null)]
        };

        using var libro = new XLWorkbook(new MemoryStream(new ExportadorReportes().ExportarExcel(reporte)));
        var celda = libro.Worksheet(1).CellsUsed().Single(c => c.GetString() == peligroso);

        celda.HasFormula.Should().BeFalse();
        celda.Style.IncludeQuotePrefix.Should().BeTrue();
    }
}

public class AuditoriaAutomaticaTests
{
    [Fact]
    public async Task SaveChanges_CompletaCreatedByYModifiedByConElUsuarioActual()
    {
        var opciones = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(new Microsoft.Data.Sqlite.SqliteConnection("DataSource=:memory:")).Options;
        await using var ctx = new SqliteTestDbContext(opciones, new UsuarioActualFalso { Id = 1, Nombre = "Ana Pérez" });
        await ctx.Database.OpenConnectionAsync();
        await ctx.Database.EnsureCreatedAsync();

        var cat = new Categoria { Nombre = "X" };
        ctx.Categorias.Add(cat);
        await ctx.SaveChangesAsync();
        cat.Descripcion = "cambio";
        await ctx.SaveChangesAsync();

        cat.CreatedBy.Should().Be("Ana Pérez");
        cat.ModifiedBy.Should().Be("Ana Pérez");
    }
}
