using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NovaTech.Domain.Entities;

namespace NovaTech.Infrastructure.Data.Configurations;

public class CierreCajaConfiguration : IEntityTypeConfiguration<CierreCaja>
{
    public const int ObservacionLongitudMaxima = 500;
    public const int MotivoRechazoLongitudMaxima = 500;

    public void Configure(EntityTypeBuilder<CierreCaja> builder)
    {
        builder.ToTable("CierresCaja", t =>
        {
            t.HasCheckConstraint("CK_CierresCaja_Declarado",
                "[EfectivoDeclarado] >= 0 AND [TarjetaDeclarado] >= 0 AND [TransferenciaDeclarado] >= 0");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Fecha).HasColumnType("date");
        foreach (var monto in new[]
        {
            nameof(CierreCaja.SistemaEfectivo), nameof(CierreCaja.SistemaTarjeta), nameof(CierreCaja.SistemaTransferencia),
            nameof(CierreCaja.SistemaDevoluciones), nameof(CierreCaja.EfectivoDeclarado), nameof(CierreCaja.TarjetaDeclarado),
            nameof(CierreCaja.TransferenciaDeclarado)
        })
        {
            builder.Property(monto).HasColumnType("decimal(18,2)");
        }

        builder.Property(x => x.Estado).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Observacion).HasMaxLength(ObservacionLongitudMaxima);
        builder.Property(x => x.MotivoRechazo).HasMaxLength(MotivoRechazoLongitudMaxima);

        // Un solo cuadre vigente (pendiente o aprobado) por cajero y día: la barrera final contra dos envíos simultáneos.
        builder.HasIndex(x => new { x.CajeroId, x.Fecha }).IsUnique().HasFilter("[Estado] <> 'Rechazado'");

        builder.HasOne(x => x.Cajero).WithMany().HasForeignKey(x => x.CajeroId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.RevisadoPor).WithMany().HasForeignKey(x => x.RevisadoPorId).OnDelete(DeleteBehavior.Restrict);
    }
}
