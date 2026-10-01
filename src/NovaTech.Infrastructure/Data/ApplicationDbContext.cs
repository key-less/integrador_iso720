using Microsoft.EntityFrameworkCore;
using NovaTech.Domain.Entities;

namespace NovaTech.Infrastructure.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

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
        }
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var entries = ChangeTracker.Entries<BaseEntity>();
        foreach (var entry in entries)
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = DateTime.UtcNow;
                entry.Entity.IsActive = true;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.ModifiedAt = DateTime.UtcNow;
            }
        }
        return base.SaveChangesAsync(cancellationToken);
    }
}
