using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NovaTech.Domain.Entities;

namespace NovaTech.Infrastructure.Data.Configurations;

public class NotaCreditoConfiguration : IEntityTypeConfiguration<NotaCredito>
{
    public void Configure(EntityTypeBuilder<NotaCredito> builder)
    {
        builder.ToTable("NotasCredito", t =>
        {
            t.HasCheckConstraint("CK_NotasCredito_Monto", "[Monto] > 0");
            t.HasCheckConstraint("CK_NotasCredito_MontoItbis", "[MontoItbis] >= 0");
            t.HasCheckConstraint("CK_NotasCredito_SaldoAFavor", "[SaldoAFavor] >= 0 AND [SaldoAFavor] <= [Monto]");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.NumeroNota).IsRequired().HasMaxLength(30);
        builder.Property(x => x.NCF).HasMaxLength(19);
        builder.Property(x => x.Motivo).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Monto).HasColumnType("decimal(18,2)");
        builder.Property(x => x.MontoItbis).HasColumnType("decimal(18,2)");
        builder.Property(x => x.SaldoAFavor).HasColumnType("decimal(18,2)");
        builder.Property(x => x.Fecha).HasDefaultValueSql("GETUTCDATE()");

        builder.HasIndex(x => x.NumeroNota).IsUnique();

        builder.HasOne(x => x.Factura).WithMany(x => x.NotasCredito).HasForeignKey(x => x.FacturaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Detalles).WithOne(x => x.NotaCredito).HasForeignKey(x => x.NotaCreditoId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class DetalleNotaCreditoConfiguration : IEntityTypeConfiguration<DetalleNotaCredito>
{
    public void Configure(EntityTypeBuilder<DetalleNotaCredito> builder)
    {
        builder.ToTable("DetalleNotasCredito", t =>
        {
            t.HasCheckConstraint("CK_DetalleNotasCredito_Cantidad", "[Cantidad] > 0");
            t.HasCheckConstraint("CK_DetalleNotasCredito_Importe", "[Importe] >= 0");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Importe).HasColumnType("decimal(18,2)");
        builder.HasOne(x => x.DetalleVenta).WithMany().HasForeignKey(x => x.DetalleVentaId).OnDelete(DeleteBehavior.Restrict);
    }
}
