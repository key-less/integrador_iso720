using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NovaTech.Domain.Entities;

namespace NovaTech.Infrastructure.Data.Configurations;

public class PagoConfiguration : IEntityTypeConfiguration<Pago>
{
    public void Configure(EntityTypeBuilder<Pago> builder)
    {
        builder.ToTable("Pagos", t => t.HasCheckConstraint("CK_Pagos_Monto", "[Monto] > 0"));
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Monto).HasColumnType("decimal(18,2)");
        builder.Property(x => x.MetodoPago).IsRequired().HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.Referencia).HasMaxLength(60);
        builder.Property(x => x.Fecha).HasDefaultValueSql("GETUTCDATE()");

        builder.HasOne(x => x.CuentaPorCobrar).WithMany(x => x.Pagos).HasForeignKey(x => x.CuentaPorCobrarId).OnDelete(DeleteBehavior.Restrict);
    }
}
