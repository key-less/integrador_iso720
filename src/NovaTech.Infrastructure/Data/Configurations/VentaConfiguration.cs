using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NovaTech.Domain.Entities;

namespace NovaTech.Infrastructure.Data.Configurations;

public class VentaConfiguration : IEntityTypeConfiguration<Venta>
{
    public const int MotivoRechazoLongitudMaxima = 500;

    public void Configure(EntityTypeBuilder<Venta> builder)
    {
        builder.ToTable("Ventas", t =>
        {
            t.HasCheckConstraint("CK_Ventas_SubTotal", "[SubTotal] >= 0");
            t.HasCheckConstraint("CK_Ventas_ImpuestoTotal", "[ImpuestoTotal] >= 0");
            t.HasCheckConstraint("CK_Ventas_DescuentoTotal", "[DescuentoTotal] >= 0");
            t.HasCheckConstraint("CK_Ventas_TotalGeneral", "[TotalGeneral] >= 0");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.NumeroVenta).IsRequired().HasMaxLength(30);
        builder.Property(x => x.SubTotal).HasColumnType("decimal(18,2)");
        builder.Property(x => x.ImpuestoTotal).HasColumnType("decimal(18,2)");
        builder.Property(x => x.FechaVenta).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(x => x.DescuentoTotal).HasColumnType("decimal(18,2)").HasDefaultValue(0.00m);
        builder.Property(x => x.TotalGeneral).HasColumnType("decimal(18,2)");
        builder.Property(x => x.EstadoVenta).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.MetodoPago).IsRequired().HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.MotivoRechazo).HasMaxLength(MotivoRechazoLongitudMaxima);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasIndex(x => x.NumeroVenta).IsUnique();
        // Idempotencia: la clave es opcional, pero cuando existe no puede repetirse. El filtro permite
        // varias ventas sin clave (datos históricos). La restricción única es la barrera final contra
        // dos solicitudes simultáneas con la misma clave.
        builder.HasIndex(x => x.ClaveOperacion).IsUnique().HasFilter("[ClaveOperacion] IS NOT NULL");

        builder.HasMany(x => x.Detalles)
               .WithOne(x => x.Venta)
               .HasForeignKey(x => x.VentaId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.RevisadaPor)
               .WithMany()
               .HasForeignKey(x => x.RevisadaPorId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Factura)
               .WithOne(x => x.Venta)
               .HasForeignKey<Factura>(x => x.VentaId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
