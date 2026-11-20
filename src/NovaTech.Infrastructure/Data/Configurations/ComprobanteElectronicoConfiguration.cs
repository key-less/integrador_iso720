using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NovaTech.Domain.Entities;

namespace NovaTech.Infrastructure.Data.Configurations;

public class ComprobanteElectronicoConfiguration : IEntityTypeConfiguration<ComprobanteElectronico>
{
    public void Configure(EntityTypeBuilder<ComprobanteElectronico> builder)
    {
        // Un comprobante pertenece a una factura o a una nota de crédito, nunca a ambas ni a ninguna.
        builder.ToTable("ComprobantesElectronicos", t => t.HasCheckConstraint("CK_ComprobantesElectronicos_Origen",
            "([FacturaId] IS NOT NULL AND [NotaCreditoId] IS NULL) OR ([FacturaId] IS NULL AND [NotaCreditoId] IS NOT NULL)"));
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TipoEcf).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.ENcf).IsRequired().HasMaxLength(ComprobanteElectronico.LongitudENcf);
        builder.Property(x => x.XmlFirmado).IsRequired();
        builder.Property(x => x.CodigoSeguridad).IsRequired().HasMaxLength(ComprobanteElectronico.LongitudCodigoSeguridad);
        builder.Property(x => x.EstadoDgii).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.TrackId).HasMaxLength(64);
        builder.Property(x => x.MensajeDgii).HasMaxLength(500);

        // Un e-NCF no puede emitirse dos veces: es la barrera final si la secuencia fallara.
        builder.HasIndex(x => x.ENcf).IsUnique();

        builder.HasOne(x => x.Factura).WithMany(x => x.Comprobantes).HasForeignKey(x => x.FacturaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.NotaCredito).WithMany(x => x.Comprobantes).HasForeignKey(x => x.NotaCreditoId).OnDelete(DeleteBehavior.Restrict);
    }
}
