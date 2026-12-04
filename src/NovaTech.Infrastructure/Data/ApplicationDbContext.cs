using Microsoft.EntityFrameworkCore;
using NovaTech.Domain.Abstractions;
using NovaTech.Domain.Entities;

namespace NovaTech.Infrastructure.Data;

public class ApplicationDbContext : DbContext
{
    public const int LongitudMaximaAuditoria = 256;

    private readonly IUsuarioActual? _usuarioActual;

    // El segundo parámetro es opcional: las pruebas y las herramientas de diseño (dotnet ef) crean el
    // contexto sin sesión, y en ese caso CreatedBy/ModifiedBy conservan lo que el servicio haya asignado.
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options, IUsuarioActual? usuarioActual = null) : base(options)
    {
        _usuarioActual = usuarioActual;
    }

    public DbSet<Rol> Roles { get; set; } = null!;
    public DbSet<Usuario> Usuarios { get; set; } = null!;
    public DbSet<Cliente> Clientes { get; set; } = null!;
    public DbSet<Categoria> Categorias { get; set; } = null!;
    public DbSet<Producto> Productos { get; set; } = null!;
    public DbSet<Inventario> Inventarios { get; set; } = null!;
    public DbSet<Venta> Ventas { get; set; } = null!;
    public DbSet<DetalleVenta> DetallesVenta { get; set; } = null!;
    public DbSet<Factura> Facturas { get; set; } = null!;
    public DbSet<CuentaPorCobrar> CuentasPorCobrar { get; set; } = null!;
    public DbSet<RegistroAuditoria> RegistrosAuditoria { get; set; } = null!;
    public DbSet<ComprobanteElectronico> ComprobantesElectronicos { get; set; } = null!;
    public DbSet<Secuencia> Secuencias { get; set; } = null!;
    public DbSet<NotaCredito> NotasCredito { get; set; } = null!;
    public DbSet<DetalleNotaCredito> DetallesNotaCredito { get; set; } = null!;
    public DbSet<Pago> Pagos { get; set; } = null!;

    // ── Mensajería (Parte 3) ── outbox del productor y tablas propias del Worker.
    public DbSet<MensajeSalida> MensajesSalida { get; set; } = null!;
    public DbSet<MensajeProcesado> MensajesProcesados { get; set; } = null!;
    public DbSet<NotificacionVenta> NotificacionesVenta { get; set; } = null!;
    public DbSet<NotificacionPago> NotificacionesPago { get; set; } = null!;
    public DbSet<ResumenVentasDiario> ResumenesVentasDiarios { get; set; } = null!;
    public DbSet<CierreCaja> CierresCaja { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Rol>().HasQueryFilter(x => x.IsActive);
        modelBuilder.Entity<Usuario>().HasQueryFilter(x => x.IsActive);
        modelBuilder.Entity<Cliente>().HasQueryFilter(x => x.IsActive);
        modelBuilder.Entity<Categoria>().HasQueryFilter(x => x.IsActive);
        modelBuilder.Entity<Producto>().HasQueryFilter(x => x.IsActive);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);

        foreach (var entidad in modelBuilder.Model.GetEntityTypes().Where(e => typeof(BaseEntity).IsAssignableFrom(e.ClrType)))
        {
            var builder = modelBuilder.Entity(entidad.ClrType);
            builder.Property(nameof(BaseEntity.CreatedAt)).HasDefaultValueSql("GETUTCDATE()");
            builder.Property(nameof(BaseEntity.IsActive)).HasDefaultValue(true).HasSentinel(true);
            builder.Property(nameof(BaseEntity.CreatedBy)).HasMaxLength(LongitudMaximaAuditoria);
            builder.Property(nameof(BaseEntity.ModifiedBy)).HasMaxLength(LongitudMaximaAuditoria);
        }
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var autor = Truncar(_usuarioActual?.Nombre);
        var entries = ChangeTracker.Entries<BaseEntity>();
        foreach (var entry in entries)
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = DateTime.UtcNow;
                entry.Entity.IsActive = true;
                if (autor is not null) entry.Entity.CreatedBy = autor;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.ModifiedAt = DateTime.UtcNow;
                if (autor is not null) entry.Entity.ModifiedBy = autor;
            }
        }
        return base.SaveChangesAsync(cancellationToken);
    }

    private static string? Truncar(string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? null : valor.Length <= LongitudMaximaAuditoria ? valor : valor[..LongitudMaximaAuditoria];
}
