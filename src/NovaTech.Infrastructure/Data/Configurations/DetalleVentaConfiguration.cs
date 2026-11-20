using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NovaTech.Domain.Entities;

namespace NovaTech.Infrastructure.Data.Configurations;

public class DetalleVentaConfiguration : IEntityTypeConfiguration<DetalleVenta>
{
    public void Configure(EntityTypeBuilder<DetalleVenta> builder)
    {
        builder.ToTable("DetalleVentas", t =>
        {
            t.HasCheckConstraint("CK_DetalleVentas_Cantidad", "[Cantidad] > 0");
            t.HasCheckConstraint("CK_DetalleVentas_PrecioUnitario", "[PrecioUnitario] >= 0");
            t.HasCheckConstraint("CK_DetalleVentas_Descuento", "[Descuento] >= 0");
            t.HasCheckConstraint("CK_DetalleVentas_DescuentoPorcentaje", "[DescuentoPorcentaje] >= 0 AND [DescuentoPorcentaje] <= 100");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.PrecioUnitario).HasColumnType("decimal(18,2)");
        builder.Property(x => x.DescuentoPorcentaje).HasColumnType("decimal(5,2)").HasDefaultValue(0.00m);
        builder.Property(x => x.Descuento).HasColumnType("decimal(18,2)").HasDefaultValue(0.00m);
        builder.Property(x => x.SubTotalLinea).HasColumnType("decimal(18,2)");
    }
}
