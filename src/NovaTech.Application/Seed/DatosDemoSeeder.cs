using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NovaTech.Application.DTOs;
using NovaTech.Application.Ecf;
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

    /// <summary>Contraseña común de los usuarios de demostración; solo existe en appsettings.Development.json o en user-secrets.</summary>
    public string? PasswordUsuarios { get; set; }

    public int CantidadVentas { get; set; } = 60;
    public int DiasHistorial { get; set; } = 90;
}

/// <summary>
/// Genera usuarios por rol, un historial de ventas de los últimos meses, cobros, notas de crédito y prefacturas
/// pendientes para que los reportes y la demostración muestren datos. Todo pasa por los mismos servicios que usa
/// la aplicación, de modo que respeta existencias, crédito, descuentos, numeración fiscal y auditoría; las ventas
/// después solo se retrofechan. Es idempotente: si ya hay más de un puñado de ventas, no hace nada.
/// </summary>
public sealed class DatosDemoSeeder
{
    private const int UmbralVentasExistentes = 5;

    private static readonly (string Nombre, string Email, string Rol)[] UsuariosDemo =
    [
        ("Carla Peña Santos", "supervisor@novatech.com", RolesSistema.Supervisor),
        ("Luis Miguel Rosario", "vendedor@novatech.com", RolesSistema.Vendedor),
        ("Ana Lucía Castillo", "vendedora2@novatech.com", RolesSistema.Vendedor),
        ("Pedro Julio Marte", "almacen@novatech.com", RolesSistema.Almacen),
        ("Sofía Valdez Núñez", "facturacion@novatech.com", RolesSistema.Facturacion)
    ];

    // Empresas y personas ficticias; los documentos solo cumplen el dígito verificador.
    private static readonly (string Documento, TipoDocumento Tipo, string Nombre, string Email, string Telefono, string Direccion, decimal Limite)[] ClientesDemo =
    [
        ("130000026", TipoDocumento.RNC, "Constructora Gamma SRL", "compras@gamma.com.do", "809-555-0110", "Av. Abraham Lincoln 1003, Torre Profesional Biltmore, Santo Domingo", 400_000m),
        ("130000034", TipoDocumento.RNC, "Clínica Delta SRL", "ti@clinicadelta.com.do", "809-555-0111", "Av. Independencia 512, Gazcue, Santo Domingo", 250_000m),
        ("130000042", TipoDocumento.RNC, "Colegio Bilingüe Los Prados SRL", "administracion@colegiolosprados.edu.do", "809-555-0112", "Calle Nicolás Ureña de Mendoza 28, Los Prados, Santo Domingo", 300_000m),
        ("130000052", TipoDocumento.RNC, "Farmacia Villa Olga SRL", "gerencia@farmaciavillaolga.com.do", "809-555-0113", "Av. Juan Pablo Duarte 164, Villa Olga, Santiago de los Caballeros", 150_000m),
        ("00100000025", TipoDocumento.Cedula, "Carlos Méndez Rivas", "carlos.mendez@gmail.com", "829-555-0114", "Calle El Conde 105, Zona Colonial, Santo Domingo", 0m),
        ("00100000033", TipoDocumento.Cedula, "Laura Jiménez Peralta", "laura.jimenez@outlook.com", "809-555-0115", "Calle Dr. Delgado 36, Gazcue, Santo Domingo", 40_000m),
        ("40200000129", TipoDocumento.Cedula, "Rafael Tejada Brito", "rafael.tejada@gmail.com", "849-555-0116", "Av. Estrella Sadhalá 88, Santiago de los Caballeros", 0m),
        ("03100000219", TipoDocumento.Cedula, "Yolanda Guzmán Almonte", "yolanda.guzman@yahoo.com", "809-555-0117", "Calle Beller 61, Puerto Plata", 25_000m)
    ];

    private static readonly MetodoPago[] MetodosContado = [MetodoPago.Efectivo, MetodoPago.Tarjeta, MetodoPago.Transferencia];

    private readonly ApplicationDbContext _context;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IOptions<FacturacionOptions> _facturacion;
    private readonly IOptions<EcfOptions> _ecf;
    private readonly FirmadorXml _firmador;
    private readonly IEmisorEcf _emisor;
    private readonly ILogger<DatosDemoSeeder> _logger;

    public DatosDemoSeeder(ApplicationDbContext context, IPasswordHasher passwordHasher, IOptions<FacturacionOptions> facturacion,
        IOptions<EcfOptions> ecf, FirmadorXml firmador, IEmisorEcf emisor, ILogger<DatosDemoSeeder> logger)
    {
        _context = context;
        _passwordHasher = passwordHasher;
        _facturacion = facturacion;
        _ecf = ecf;
        _firmador = firmador;
        _emisor = emisor;
        _logger = logger;
    }

    private EmisionService Emision(IUsuarioActual usuario) => new(_context, usuario, _facturacion, _ecf, _firmador, _emisor);

    private VentaService Ventas(IUsuarioActual usuario) => new(_context, usuario, _facturacion, _ecf, Emision(usuario));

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
        var notas = await SembrarNotasCreditoAsync();
        var prefacturas = await SembrarPrefacturasAsync();
        await SimularRotacionAsync();

        _logger.LogInformation("Datos de demostración: {Ventas} ventas registradas, {Rechazadas} rechazadas por reglas de negocio, {Cobros} cobros, " +
                               "{Notas} notas de crédito y {Prefacturas} prefacturas pendientes.",
            registradas, rechazadas, cobros, notas, prefacturas);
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

        foreach (var c in ClientesDemo.Where(c => !existentes.Contains(c.Documento)))
        {
            _context.Clientes.Add(new Cliente
            {
                NumeroDocumento = c.Documento,
                TipoDocumento = c.Tipo,
                NombreCompleto = c.Nombre,
                RazonSocial = c.Tipo == TipoDocumento.RNC ? c.Nombre : null,
                Email = c.Email,
                Telefono = c.Telefono,
                Direccion = c.Direccion,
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

            var servicio = Ventas(new UsuarioSemilla(vendedor.Id, vendedor.NombreCompleto, vendedor.Rol));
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
        var servicio = new FacturacionService(_context, new UsuarioSemilla(cobrador.Id, cobrador.NombreCompleto, cobrador.Rol), _facturacion, _ecf);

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
    /// Dos notas de crédito sobre facturas de contado recientes: una devolución parcial y una anulación completa.
    /// Las emite la supervisión, que es quien tiene ese permiso en la matriz.
    /// </summary>
    private async Task<int> SembrarNotasCreditoAsync()
    {
        var supervisor = await _context.Usuarios
            .Where(u => u.Rol.Nombre == RolesSistema.Supervisor || u.Rol.Nombre == RolesSistema.Administrador)
            .OrderBy(u => u.Rol.Nombre == RolesSistema.Supervisor ? 0 : 1)
            .Select(u => new { u.Id, u.NombreCompleto, Rol = u.Rol.Nombre })
            .FirstAsync();
        var actor = new UsuarioSemilla(supervisor.Id, supervisor.NombreCompleto, supervisor.Rol);
        var servicio = new NotaCreditoService(_context, actor, Emision(actor), _facturacion, _ecf);

        var candidatas = await _context.Facturas.AsNoTracking()
            .Where(f => f.EstadoFactura == EstadoFactura.Pagada && f.MetodoPago != MetodoPago.Credito)
            .OrderByDescending(f => f.FechaEmision)
            .Select(f => new { f.Id, Lineas = f.Venta.Detalles.OrderBy(d => d.Id).Select(d => new { d.Id, d.Cantidad }).ToList() })
            .Take(12)
            .ToListAsync();

        var notas = 0;

        // Parcial: una unidad de una factura que tenga más de una, para que la factura siga vigente.
        if (candidatas.FirstOrDefault(f => f.Lineas.Sum(l => l.Cantidad) > 1) is { } parcial)
        {
            var r = await servicio.EmitirAsync(new NotaCreditoViewModel
            {
                FacturaId = parcial.Id,
                Motivo = "Devolución de una unidad: el cliente recibió el equipo con el empaque dañado.",
                EsTotal = false,
                Lineas = [new LineaNotaCreditoViewModel { DetalleVentaId = parcial.Lineas[0].Id, Cantidad = 1 }]
            });
            if (r.Exito) notas++;

            candidatas.Remove(parcial);
        }

        if (candidatas.FirstOrDefault() is { } total)
        {
            var r = await servicio.EmitirAsync(new NotaCreditoViewModel
            {
                FacturaId = total.Id,
                Motivo = "Factura emitida a nombre del cliente equivocado; se anula y se factura de nuevo.",
                EsTotal = true
            });
            if (r.Exito) notas++;
        }

        _context.ChangeTracker.Clear();
        return notas;
    }

    /// <summary>
    /// Borradores sin emitir, uno por vendedor y uno de la supervisión, para que la pantalla de prefacturas y la
    /// vista previa tengan con qué demostrarse. No descuentan inventario ni consumen e-NCF.
    /// </summary>
    private async Task<int> SembrarPrefacturasAsync()
    {
        var autores = await _context.Usuarios
            .Where(u => u.Rol.Nombre == RolesSistema.Vendedor || u.Rol.Nombre == RolesSistema.Supervisor)
            .OrderBy(u => u.Id)
            .Select(u => new { u.Id, u.NombreCompleto, Rol = u.Rol.Nombre })
            .ToListAsync();
        var clientes = await _context.Clientes.OrderBy(c => c.Id).Select(c => new { c.Id, c.LimiteCredito }).ToListAsync();
        var productos = await _context.Productos.OrderBy(p => p.CodigoSKU).Select(p => p.Id).ToListAsync();
        if (autores.Count == 0 || clientes.Count == 0 || productos.Count == 0) return 0;

        var random = new Random(34);
        var guardadas = 0;
        foreach (var autor in autores)
        {
            var cliente = clientes[random.Next(clientes.Count)];
            var actor = new UsuarioSemilla(autor.Id, autor.NombreCompleto, autor.Rol);
            var r = await Ventas(actor).GuardarPrefacturaAsync(new VentaCreateViewModel
            {
                ClienteId = cliente.Id,
                MetodoPago = cliente.LimiteCredito > 0 && random.Next(2) == 0 ? MetodoPago.Credito : MetodoPago.Transferencia,
                DiasCredito = 30,
                Lineas = productos.OrderBy(_ => random.Next()).Take(random.Next(2, 4))
                    .Select(id => new VentaLineaViewModel { ProductoId = id, Cantidad = random.Next(1, 3) })
                    .ToList()
            });
            if (r.Exito) guardadas++;
        }

        _context.ChangeTracker.Clear();
        return guardadas;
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
