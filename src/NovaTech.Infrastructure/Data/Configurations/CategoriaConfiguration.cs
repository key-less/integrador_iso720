using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NovaTech.Domain.Entities;

namespace NovaTech.Infrastructure.Data.Configurations;

public class CategoriaConfiguration : IEntityTypeConfiguration<Categoria>
{
    public void Configure(EntityTypeBuilder<Categoria> builder)
    {
        builder.ToTable("Categorias");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Nombre).IsRequired().HasMaxLength(80);
        builder.Property(x => x.Descripcion).HasMaxLength(250);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasIndex(x => x.Nombre).IsUnique();

        builder.HasMany(x => x.Productos)
               .WithOne(x => x.Categoria)
               .HasForeignKey(x => x.CategoriaId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
