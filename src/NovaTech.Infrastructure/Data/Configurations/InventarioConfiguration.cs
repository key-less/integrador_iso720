using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NovaTech.Domain.Entities;

namespace NovaTech.Infrastructure.Data.Configurations;

public class InventarioConfiguration : IEntityTypeConfiguration<Inventario>
{
    public void Configure(EntityTypeBuilder<Inventario> builder)
    {
        builder.ToTable("Inventarios", t =>
        {
            t.HasCheckConstraint("CK_Inventarios_CantidadStock", "[CantidadStock] >= 0");
            t.HasCheckConstraint("CK_Inventarios_CantidadReservada", "[CantidadReservada] >= 0");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.CantidadStock).HasDefaultValue(0);
        builder.Property(x => x.CantidadReservada).HasDefaultValue(0);
        builder.Property(x => x.CantidadDisponible).HasComputedColumnSql("[CantidadStock] - [CantidadReservada]", stored: false);
        builder.Property(x => x.UbicacionAlmacen).HasMaxLength(50);
        builder.Property(x => x.UltimaActualizacion).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(x => x.RowVersion).IsRowVersion();
    }
}
