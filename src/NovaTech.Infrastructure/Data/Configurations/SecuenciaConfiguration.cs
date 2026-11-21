using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NovaTech.Domain.Entities;

namespace NovaTech.Infrastructure.Data.Configurations;

public class SecuenciaConfiguration : IEntityTypeConfiguration<Secuencia>
{
    /// <summary>Vencimiento del rango de e-NCF de pruebas.</summary>
    public static readonly DateTime VencimientoRangoPruebas = new(2027, 12, 31);

    public const long TopeRangoPruebas = 5000;

    public void Configure(EntityTypeBuilder<Secuencia> builder)
    {
        builder.ToTable("Secuencias", t => t.HasCheckConstraint("CK_Secuencias_Siguiente", "[Siguiente] >= 1"));
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Clave).IsRequired().HasMaxLength(10);
        builder.HasIndex(x => x.Clave).IsUnique();

        builder.HasData(
            new Secuencia { Id = 1, Clave = "E31", Siguiente = 1, Hasta = TopeRangoPruebas, FechaVencimiento = VencimientoRangoPruebas },
            new Secuencia { Id = 2, Clave = "E32", Siguiente = 1, Hasta = TopeRangoPruebas, FechaVencimiento = VencimientoRangoPruebas },
            new Secuencia { Id = 3, Clave = "E34", Siguiente = 1, Hasta = TopeRangoPruebas, FechaVencimiento = VencimientoRangoPruebas },
            new Secuencia { Id = 4, Clave = Secuencia.Prefactura, Siguiente = 1 },
            new Secuencia { Id = 5, Clave = Secuencia.Venta, Siguiente = 1 },
            new Secuencia { Id = 6, Clave = Secuencia.Factura, Siguiente = 1 },
            new Secuencia { Id = 7, Clave = Secuencia.NotaCredito, Siguiente = 1 },
            new Secuencia { Id = 8, Clave = Secuencia.Recibo, Siguiente = 1 });
    }
}
