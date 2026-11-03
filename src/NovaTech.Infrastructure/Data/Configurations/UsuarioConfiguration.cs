using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NovaTech.Domain.Entities;

namespace NovaTech.Infrastructure.Data.Configurations;

public class UsuarioConfiguration : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> builder)
    {
        builder.ToTable("Usuarios");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.NombreCompleto).IsRequired().HasMaxLength(100);
        builder.Property(x => x.Email).IsRequired().HasMaxLength(100);
        builder.Property(x => x.PasswordHash).IsRequired().HasMaxLength(256);
        builder.Property(x => x.Telefono).HasMaxLength(20);
        builder.Property(x => x.IntentosFallidos).HasDefaultValue(0);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasIndex(x => x.Email).IsUnique();

        builder.HasMany(x => x.Ventas)
               .WithOne(x => x.Usuario)
               .HasForeignKey(x => x.UsuarioId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
