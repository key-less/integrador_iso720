using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NovaTech.Domain.Entities;

namespace NovaTech.Infrastructure.Data.Configurations;

public class FacturaConfiguration : IEntityTypeConfiguration<Factura>
{
    public void Configure(EntityTypeBuilder<Factura> builder)
    {
        builder.ToTable("Facturas", t => t.HasCheckConstraint("CK_Facturas_MontoTotal", "[MontoTotal] >= 0"));
        builder.HasKey(x => x.Id);

        builder.Property(x => x.NumeroFactura).IsRequired().HasMaxLength(30);
        builder.Property(x => x.NCF).HasMaxLength(19);
        builder.Property(x => x.FechaEmision).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(x => x.MontoTotal).HasColumnType("decimal(18,2)");
        builder.Property(x => x.MetodoPago).IsRequired().HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.EstadoFactura).IsRequired().HasConversion<string>().HasMaxLength(20);

        builder.HasIndex(x => x.NumeroFactura).IsUnique();
        // Un NCF no puede emitirse dos veces; las facturas sin NCF (consumo interno) quedan fuera del índice.
        builder.HasIndex(x => x.NCF).IsUnique().HasFilter("[NCF] IS NOT NULL");
        builder.HasIndex(x => x.FechaEmision);

        builder.HasOne(x => x.CuentaPorCobrar)
               .WithOne(x => x.Factura)
               .HasForeignKey<CuentaPorCobrar>(x => x.FacturaId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.UsuarioEmisor)
               .WithMany()
               .HasForeignKey(x => x.UsuarioEmisorId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
