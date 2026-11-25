using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NovaTech.Domain.Entities;

namespace NovaTech.Infrastructure.Data.Configurations;

public class ResumenVentasDiarioConfiguration : IEntityTypeConfiguration<ResumenVentasDiario>
{
    public void Configure(EntityTypeBuilder<ResumenVentasDiario> builder)
    {
        builder.ToTable("ResumenesVentasDiarios", t => t.HasCheckConstraint("CK_ResumenesVentasDiarios_Cantidad", "[Cantidad] >= 0"));
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Fecha).HasColumnType("date");
        builder.Property(x => x.Total).HasColumnType("decimal(18,2)");
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasIndex(x => x.Fecha).IsUnique();
    }
}
