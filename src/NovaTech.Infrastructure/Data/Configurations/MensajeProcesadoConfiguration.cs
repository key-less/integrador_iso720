using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NovaTech.Domain.Entities;

namespace NovaTech.Infrastructure.Data.Configurations;

public class MensajeProcesadoConfiguration : IEntityTypeConfiguration<MensajeProcesado>
{
    public void Configure(EntityTypeBuilder<MensajeProcesado> builder)
    {
        builder.ToTable("MensajesProcesados");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Tipo).IsRequired().HasMaxLength(100);
        builder.Property(x => x.Consumidor).IsRequired().HasMaxLength(100);

        // La idempotencia descansa en este índice: dos entregas simultáneas del mismo evento no pueden ganar ambas.
        builder.HasIndex(x => x.EventoId).IsUnique();
        builder.HasIndex(x => x.ProcesadoEn);
    }
}
