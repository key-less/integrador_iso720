using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Application.Options;
using NovaTech.Application.Services;
using NovaTech.Application.Validation;
using NovaTech.Domain.Abstractions;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Seed;

public sealed class DatosDemoOptions
{
    public const string Seccion = "DatosDemo";

    /// <summary>Solo se siembra si se habilita explícitamente (nunca en producción ni en las pruebas).</summary>
    public bool Habilitar { get; set; }

    /// <summary>Contraseña común de los usuarios de demostración; viene de user-secrets, nunca del repositorio.</summary>
    public string? PasswordUsuarios { get; set; }

    public int CantidadVentas { get; set; } = 60;
    public int DiasHistorial { get; set; } = 90;
}

/// <summary>
/// Genera usuarios por rol y un historial de ventas de los últimos meses para que los reportes y la demostración
/// muestren datos. Las ventas y los cobros pasan por <see cref="VentaService"/> y <see cref="FacturacionService"/>,
/// de modo que respetan existencias, crédito, descuentos y auditoría; después solo se retrofechan.
/// Es idempotente: si ya hay más de un puñado de ventas, no hace nada.
/// </summary>
public sealed class DatosDemoSeeder
{
    private const int UmbralVentasExistentes = 5;

    private static readonly (string Nombre, string Email, string Rol)[] UsuariosDemo =
    [
        ("Carla Supervisora", "supervisor@novatech.com", RolesSistema.Supervisor),
        ("Luis Vendedor", "vendedor@novatech.com", RolesSistema.Vendedor),
        ("Ana Vendedora", "vendedora2@novatech.com", RolesSistema.Vendedor),
        ("Pedro Almacén", "almacen@novatech.com", RolesSistema.Almacen),
        ("Sofía Facturación", "facturacion@novatech.com", RolesSistema.Facturacion)
    ];

    private static readonly (string Documento, TipoDocumento Tipo, string Nombre, string Email, decimal Limite)[] ClientesDemo =
    [
        ("130000026", TipoDocumento.RNC, "Constructora Gamma SRL", "compras@gamma.com.do", 400000m),
        ("130000034", TipoDocumento.RNC, "Clínica Delta", "ti@clinicadelta.com.do", 250000m),
        ("00100000025", TipoDocumento.Cedula, "Carlos Méndez", "carlos.mendez@gmail.com", 0m),
        ("00100000033", TipoDocumento.Cedula, "Laura Jiménez", "laura.jimenez@outlook.com", 40000m)
    ];

    private static readonly MetodoPago[] MetodosContado = [MetodoPago.Efectivo, MetodoPago.Tarjeta, MetodoPago.Transferencia];

    private readonly ApplicationDbContext _context;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IOptions<FacturacionOptions> _facturacion;
    private readonly ILogger<DatosDemoSeeder> _logger;

    public DatosDemoSeeder(ApplicationDbContext context, IPasswordHasher passwordHasher, IOptions<FacturacionOptions> facturacion, ILogger<DatosDemoSeeder> logger)
    {
        _context = context;
        _passwordHasher = passwordHasher;
        _facturacion = facturacion;
        _logger = logger;
    }

    public async Task SeedAsync(DatosDemoOptions options)
    {
        if (!options.Habilitar) return;

        if (string.IsNullOrWhiteSpace(options.PasswordUsuarios) || !PasswordPolicy.Cumple(options.PasswordUsuarios))
        {
            _logger.LogWarning("Datos de demostración omitidos: configure {Clave} con una contraseña válida. {Politica}.",
                $"{DatosDemoOptions.Seccion}:{nameof(DatosDemoOptions.PasswordUsuarios)}", PasswordPolicy.Mensaje);
            return;
        }

        await SembrarUsuariosAsync(options.PasswordUsuarios);
        await SembrarClientesAsync();

        if (await _context.Ventas.IgnoreQueryFilters().CountAsync() > UmbralVentasExistentes) return;

        await ReponerInventarioAsync();
        var (registradas, rechazadas) = await SembrarVentasAsync(options);
        var cobros = await SembrarCobrosAsync();
        await SimularRotacionAsync();

        _logger.LogInformation("Datos de demostración: {Ventas} ventas registradas, {Rechazadas} rechazadas por reglas de negocio, {Cobros} cobros.",
            registradas, rechazadas, cobros);
    }

    private async Task SembrarUsuariosAsync(string password)
    {
        var roles = await _context.Roles.IgnoreQueryFilters().ToDictionaryAsync(r => r.Nombre, r => r.Id);
        var existentes = await _context.Usuarios.IgnoreQueryFilters().Select(u => u.Email).ToListAsync();

        foreach (var (nombre, email, rol) in UsuariosDemo.Where(u => !existentes.Contains(u.Email)))
        {
            _context.Usuarios.Add(new Usuario
            {
                RolId = roles[rol],
                NombreCompleto = nombre,
                Email = email,
                PasswordHash = _passwordHasher.HashPassword(password),
                CreatedBy = "Seed"
            });
        }

        await _context.SaveChangesAsync();
    }

    private async Task SembrarClientesAsync()
    {
        var existentes = await _context.Clientes.IgnoreQueryFilters().Select(c => c.NumeroDocumento).ToListAsync();

        foreach (var (c, i) in ClientesDemo.Where(c => !existentes.Contains(c.Documento)).Select((c, i) => (c, i)))
        {
            _context.Clientes.Add(new Cliente
            {
                NumeroDocumento = c.Documento,
                TipoDocumento = c.Tipo,
                NombreCompleto = c.Nombre,
                RazonSocial = c.Tipo == TipoDocumento.RNC ? c.Nombre : null,
                Email = c.Email,
                Telefono = $"809-555-01{i + 10}",
                Direccion = "Santo Domingo",
                LimiteCredito = c.Limite,
                CreatedBy = "Seed"
            });
        }

        await _context.SaveChangesAsync();
    }

    /// <summary>Sube las existencias antes del historial para que las ventas no agoten el catálogo de la demostración.</summary>
    private async Task ReponerInventarioAsync()
    {
        await _context.Inventarios.ExecuteUpdateAsync(s => s.SetProperty(i => i.CantidadStock, i => i.CantidadStock + 20));
    }

    private async Task<(int Registradas, int Rechazadas)> SembrarVentasAsync(DatosDemoOptions options)
    {
        var random = new Random(2026);
        var vendedores = await _context.Usuarios
            .Where(u => u.Rol.Nombre == RolesSistema.Administrador || u.Rol.Nombre == RolesSistema.Supervisor || u.Rol.Nombre == RolesSistema.Vendedor)
            .Select(u => new { u.Id, u.NombreCompleto, Rol = u.Rol.Nombre })
            .ToListAsync();
        var clientes = await _context.Clientes.Select(c => new { c.Id, c.LimiteCredito }).ToListAsync();
        var productos = await _context.Productos.Select(p => p.Id).ToListAsync();
        if (vendedores.Count == 0 || clientes.Count == 0 || productos.Count == 0) return (0, 0);

        // Fechas en orden cronológico: así la regla "sin cuentas vencidas" se evalúa como habría ocurrido.
        var hoy = HoraDominicana.Hoy();
        var dias = Enumerable.Range(0, options.CantidadVentas)
            .Select(_ => random.Next(1, options.DiasHistorial + 1))
            .OrderByDescending(d => d)
            .ToList();

        var registradas = 0;
        var rechazadas = 0;
        foreach (var diasAtras in dias)
        {
            var vendedor = vendedores[random.Next(vendedores.Count)];
            var cliente = clientes[random.Next(clientes.Count)];
            var lineas = productos.OrderBy(_ => random.Next()).Take(random.Next(1, 4))
                .Select(id => new VentaLineaViewModel
                {
                    ProductoId = id,
                    Cantidad = random.Next(1, 4),
                    DescuentoPorcentaje = random.Next(4) == 0 ? 5m : 0m
                })
                .ToList();

            var credito = cliente.LimiteCredito > 0 && random.Next(100) < 55;
            var metodo = credito ? MetodoPago.Credito : MetodosContado[random.Next(MetodosContado.Length)];

            var servicio = new VentaService(_context, new UsuarioSemilla(vendedor.Id, vendedor.NombreCompleto, vendedor.Rol), _facturacion);
            var resultado = await servicio.RegistrarAsync(new VentaCreateViewModel
            {
                ClienteId = cliente.Id,
                MetodoPago = metodo,
                DiasCredito = new[] { 15, 30, 45 }[random.Next(3)],
                Lineas = lineas
            });

            if (!resultado.Exito || resultado.VentaId is not { } ventaId)
            {
                rechazadas++;
                continue;
            }

            await RetrofecharAsync(ventaId, hoy.AddDays(-diasAtras).AddHours(random.Next(9, 18)).AddMinutes(random.Next(60)));
            registradas++;
        }

        return (registradas, rechazadas);
    }

    /// <summary>Mueve la venta, su factura y su cuenta por cobrar a la fecha histórica, conservando el plazo de crédito.</summary>
    private async Task RetrofecharAsync(int ventaId, DateTime fechaLocal)
    {
        var fechaUtc = fechaLocal - HoraDominicana.Desfase;
        var factura = await _context.Facturas.AsNoTracking().Where(f => f.VentaId == ventaId)
            .Select(f => new { f.Id, f.FechaEmision, f.FechaVencimiento }).SingleAsync();
        var plazo = factura.FechaVencimiento - HoraDominicana.Hoy(factura.FechaEmision);
        var vencimiento = fechaLocal.Date + plazo;

        await _context.Ventas.Where(v => v.Id == ventaId).ExecuteUpdateAsync(s => s
            .SetProperty(v => v.FechaVenta, fechaUtc).SetProperty(v => v.CreatedAt, fechaUtc));
        await _context.Facturas.Where(f => f.Id == factura.Id).ExecuteUpdateAsync(s => s
            .SetProperty(f => f.FechaEmision, fechaUtc).SetProperty(f => f.FechaVencimiento, vencimiento).SetProperty(f => f.CreatedAt, fechaUtc));
        await _context.CuentasPorCobrar.Where(c => c.FacturaId == factura.Id).ExecuteUpdateAsync(s => s
            .SetProperty(c => c.FechaVencimiento, vencimiento).SetProperty(c => c.CreatedAt, fechaUtc));
    }

    /// <summary>Salda o abona parte de las cuentas más antiguas para que el reporte de cobros tenga los tres estados.</summary>
    private async Task<int> SembrarCobrosAsync()
    {
        var cobrador = await _context.Usuarios
            .Where(u => u.Rol.Nombre == RolesSistema.Facturacion || u.Rol.Nombre == RolesSistema.Administrador)
            .OrderBy(u => u.Rol.Nombre == RolesSistema.Facturacion ? 0 : 1)
            .Select(u => new { u.Id, u.NombreCompleto, Rol = u.Rol.Nombre })
            .FirstAsync();
        var servicio = new FacturacionService(_context, new UsuarioSemilla(cobrador.Id, cobrador.NombreCompleto, cobrador.Rol));

        var cuentas = (await _context.CuentasPorCobrar.AsNoTracking()
                .Where(c => c.SaldoPendiente > 0)
                .Select(c => new { c.Id, c.SaldoPendiente, c.FechaVencimiento })
                .ToListAsync())
            .OrderBy(c => c.FechaVencimiento)
            .ToList();

        var cobros = 0;
        for (var i = 0; i < cuentas.Count; i++)
        {
            // Patrón fijo sobre las cuentas ordenadas por vencimiento: 1 de cada 4 queda sin pagar (las antiguas
            // terminan vencidas), 2 se saldan y 1 recibe un abono parcial.
            var monto = (i % 4) switch
            {
                0 => 0m,
                1 or 2 => cuentas[i].SaldoPendiente,
                _ => decimal.Round(cuentas[i].SaldoPendiente * 0.4m, 2)
            };
            if (monto <= 0) continue;

            if ((await servicio.RegistrarPagoAsync(new PagoCuentaViewModel { CuentaId = cuentas[i].Id, Monto = monto })).Exito) cobros++;
        }

        return cobros;
    }

    /// <summary>
    /// Deja dos accesorios de alta rotación por debajo del mínimo (uno agotado) para que la demostración
    /// muestre las alertas de existencia del dashboard, del inventario y del reporte.
    /// </summary>
    private async Task SimularRotacionAsync()
    {
        await _context.Inventarios.Where(i => i.Producto.CodigoSKU == "SKU-ACC-001")
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.CantidadStock, 4));
        await _context.Inventarios.Where(i => i.Producto.CodigoSKU == "SKU-ACC-002")
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.CantidadStock, 0));
    }

    private sealed record UsuarioSemilla(int? Id, string? Nombre, string? Rol) : IUsuarioActual
    {
        public string? DireccionIp => "seed";
    }
}
