using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NovaTech.Domain.Entities;

namespace NovaTech.Infrastructure.Data.Configurations;

public class CuentaPorCobrarConfiguration : IEntityTypeConfiguration<CuentaPorCobrar>
{
    public void Configure(EntityTypeBuilder<CuentaPorCobrar> builder)
    {
        builder.ToTable("CuentasPorCobrar", t =>
        {
            t.HasCheckConstraint("CK_CuentasPorCobrar_MontoOriginal", "[MontoOriginal] >= 0");
            t.HasCheckConstraint("CK_CuentasPorCobrar_SaldoPendiente", "[SaldoPendiente] >= 0");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.MontoOriginal).HasColumnType("decimal(18,2)");
        builder.Property(x => x.SaldoPendiente).HasColumnType("decimal(18,2)");
        builder.Property(x => x.EstadoCuenta).IsRequired().HasConversion<string>().HasMaxLength(20);
    }
}
