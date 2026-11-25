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
        builder.Property(x => x.NumeroRecibo).HasMaxLength(20);
        builder.Property(x => x.SaldoAnterior).HasColumnType("decimal(18,2)");

        // Un número de recibo no se repite; los cobros históricos sin número quedan fuera del índice.
        builder.HasIndex(x => x.NumeroRecibo).IsUnique().HasFilter("[NumeroRecibo] IS NOT NULL");
        // Idempotencia del cobro: misma idea que en Ventas. La restricción única es la barrera final contra
        // dos envíos simultáneos del mismo formulario.
        builder.HasIndex(x => x.ClaveOperacion).IsUnique().HasFilter("[ClaveOperacion] IS NOT NULL");
        builder.HasIndex(x => x.Fecha);

        builder.HasOne(x => x.CuentaPorCobrar).WithMany(x => x.Pagos).HasForeignKey(x => x.CuentaPorCobrarId).OnDelete(DeleteBehavior.Restrict);
    }
}
