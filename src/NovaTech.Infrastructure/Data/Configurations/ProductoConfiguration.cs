using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NovaTech.Domain.Entities;

namespace NovaTech.Infrastructure.Data.Configurations;

public class ProductoConfiguration : IEntityTypeConfiguration<Producto>
{
    public void Configure(EntityTypeBuilder<Producto> builder)
    {
        builder.ToTable("Productos", t =>
        {
            t.HasCheckConstraint("CK_Productos_PrecioUnitario", "[PrecioUnitario] >= 0");
            t.HasCheckConstraint("CK_Productos_CostoUnitario", "[CostoUnitario] >= 0");
            t.HasCheckConstraint("CK_Productos_StockMinimo", "[StockMinimo] >= 0");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.CodigoSKU).IsRequired().HasMaxLength(30);
        builder.Property(x => x.Nombre).IsRequired().HasMaxLength(120);
        builder.Property(x => x.Descripcion).HasMaxLength(500);
        builder.Property(x => x.PrecioUnitario).HasColumnType("decimal(18,2)");
        builder.Property(x => x.CostoUnitario).HasColumnType("decimal(18,2)");
        builder.Property(x => x.StockMinimo).HasDefaultValue(5).HasSentinel(5);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasIndex(x => x.CodigoSKU).IsUnique();
        builder.HasIndex(x => new { x.Nombre, x.CategoriaId, x.IsActive });

        builder.HasMany(x => x.DetallesVenta)
               .WithOne(x => x.Producto)
               .HasForeignKey(x => x.ProductoId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Inventario)
               .WithOne(x => x.Producto)
               .HasForeignKey<Inventario>(x => x.ProductoId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
