using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NovaTech.Domain.Entities;

namespace NovaTech.Infrastructure.Data.Configurations;

public class ClienteConfiguration : IEntityTypeConfiguration<Cliente>
{
    public void Configure(EntityTypeBuilder<Cliente> builder)
    {
        builder.ToTable("Clientes", t => t.HasCheckConstraint("CK_Clientes_LimiteCredito", "[LimiteCredito] >= 0"));
        builder.HasKey(x => x.Id);

        builder.Property(x => x.NumeroDocumento).IsRequired().HasMaxLength(20);
        builder.Property(x => x.TipoDocumento).IsRequired().HasConversion<string>().HasMaxLength(10);
        builder.Property(x => x.NombreCompleto).IsRequired().HasMaxLength(150);
        builder.Property(x => x.RazonSocial).HasMaxLength(150);
        builder.Property(x => x.Email).IsRequired().HasMaxLength(100);
        builder.Property(x => x.Telefono).IsRequired().HasMaxLength(20);
        builder.Property(x => x.Direccion).HasMaxLength(250);
        builder.Property(x => x.LimiteCredito).HasColumnType("decimal(18,2)").HasDefaultValue(0.00m);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasIndex(x => x.NumeroDocumento).IsUnique();
        builder.HasIndex(x => new { x.NombreCompleto, x.Email, x.IsActive });

        builder.HasMany(x => x.Ventas)
               .WithOne(x => x.Cliente)
               .HasForeignKey(x => x.ClienteId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.CuentasPorCobrar)
               .WithOne(x => x.Cliente)
               .HasForeignKey(x => x.ClienteId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
