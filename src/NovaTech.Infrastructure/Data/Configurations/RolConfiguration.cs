using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NovaTech.Domain.Entities;

namespace NovaTech.Infrastructure.Data.Configurations;

public class RolConfiguration : IEntityTypeConfiguration<Rol>
{
    public void Configure(EntityTypeBuilder<Rol> builder)
    {
        builder.ToTable("Roles");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Nombre).IsRequired().HasMaxLength(50);
        builder.Property(x => x.Descripcion).HasMaxLength(200);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasIndex(x => x.Nombre).IsUnique();

        builder.HasMany(x => x.Usuarios)
               .WithOne(x => x.Rol)
               .HasForeignKey(x => x.RolId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
