using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NovaTech.Domain.Entities;

namespace NovaTech.Infrastructure.Data.Configurations;

public class RegistroAuditoriaConfiguration : IEntityTypeConfiguration<RegistroAuditoria>
{
    public void Configure(EntityTypeBuilder<RegistroAuditoria> builder)
    {
        builder.ToTable("RegistrosAuditoria");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.FechaUtc).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(x => x.UsuarioNombre).HasMaxLength(256);
        builder.Property(x => x.Accion).IsRequired().HasMaxLength(60);
        builder.Property(x => x.Entidad).IsRequired().HasMaxLength(60);
        builder.Property(x => x.EntidadId).HasMaxLength(60);
        builder.Property(x => x.Detalle).HasMaxLength(1000);
        builder.Property(x => x.DireccionIp).HasMaxLength(45);

        builder.HasIndex(x => x.FechaUtc);
        builder.HasIndex(x => new { x.Entidad, x.EntidadId });
    }
}
