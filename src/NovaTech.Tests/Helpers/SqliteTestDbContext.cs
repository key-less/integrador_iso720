using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Tests.Helpers;

public sealed class SqliteTestDbContext : ApplicationDbContext
{
    private const string RowVersion = nameof(RowVersion);

    public SqliteTestDbContext(DbContextOptions<ApplicationDbContext> options, NovaTech.Domain.Abstractions.IUsuarioActual? usuarioActual = null) : base(options, usuarioActual) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var rowVersion = entityType.FindProperty(RowVersion);
            if (rowVersion is null) continue;

            modelBuilder.Entity(entityType.ClrType).Property(RowVersion)
                .ValueGeneratedNever()
                .IsConcurrencyToken();
        }
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified)) continue;
            if (entry.Metadata.FindProperty(RowVersion) is null) continue;

            entry.Property(RowVersion).CurrentValue = RandomNumberGenerator.GetBytes(8);
        }

        return base.SaveChangesAsync(cancellationToken);
    }
}
