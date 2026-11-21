using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NovaTech.Domain.Entities;

namespace NovaTech.Infrastructure.Data.Configurations;

public class MensajeSalidaConfiguration : IEntityTypeConfiguration<MensajeSalida>
{
    public void Configure(EntityTypeBuilder<MensajeSalida> builder)
    {
        builder.ToTable("MensajesSalida");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Tipo).IsRequired().HasMaxLength(100);
        builder.Property(x => x.ClaveEnrutamiento).IsRequired().HasMaxLength(100);
        builder.Property(x => x.Contenido).IsRequired();
        builder.Property(x => x.UltimoError).HasMaxLength(1000);

        builder.HasIndex(x => x.EventoId).IsUnique();
        // El publicador busca "pendientes en orden de llegada"; el índice filtrado mantiene barata esa consulta
        // aunque la tabla acumule miles de mensajes ya publicados.
        builder.HasIndex(x => x.Id).HasFilter("[PublicadoEn] IS NULL").HasDatabaseName("IX_MensajesSalida_Pendientes");
    }
}
