using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NovaTech.Domain.Entities;

namespace NovaTech.Infrastructure.Data.Configurations;

public class NotificacionVentaConfiguration : IEntityTypeConfiguration<NotificacionVenta>
{
    public void Configure(EntityTypeBuilder<NotificacionVenta> builder)
    {
        builder.ToTable("NotificacionesVenta");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.ClienteEmail).IsRequired().HasMaxLength(256);
        builder.Property(x => x.Asunto).IsRequired().HasMaxLength(200);
        builder.Property(x => x.RutaArchivo).IsRequired().HasMaxLength(260);

        builder.HasIndex(x => x.EventoId).IsUnique();
        builder.HasIndex(x => x.VentaId);
    }
}
