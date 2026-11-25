using Microsoft.Extensions.Options;
using NovaTech.Application.Ecf;
using NovaTech.Application.Mensajeria;
using NovaTech.Application.Options;
using NovaTech.Application.Services;
using NovaTech.Domain.Abstractions;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Tests.Helpers;

/// <summary>
/// Arma los servicios de facturación como lo hace el contenedor de la aplicación, con un certificado de
/// pruebas en memoria y el emisor simulado. Un solo certificado para toda la corrida: generar la clave RSA es lento.
/// </summary>
public static class ServiciosPrueba
{
    private static readonly Lazy<ProveedorCertificado> Certificado = new(() => new ProveedorCertificado(Options.Create(OpcionesEcf())));

    public static EcfOptions OpcionesEcf() => new() { Certificado = new CertificadoOptions { GenerarSiFalta = true } };

    public static IOptions<FacturacionOptions> OpcionesFacturacion() => Options.Create(new FacturacionOptions());

    public static FirmadorXml Firmador() => new(Certificado.Value);

    public static EmisorEcfSimulado Emisor(EcfOptions? opciones = null) => new(Options.Create(opciones ?? OpcionesEcf()));

    public static EmisionService Emision(ApplicationDbContext context, IUsuarioActual usuario, EcfOptions? ecf = null, IEmisorEcf? emisor = null) =>
        new(context, usuario, OpcionesFacturacion(), Options.Create(ecf ?? OpcionesEcf()), Firmador(), emisor ?? Emisor(ecf));

    public static VentaService Ventas(ApplicationDbContext context, IUsuarioActual usuario, EcfOptions? ecf = null, IEmisorEcf? emisor = null) =>
        new(context, usuario, OpcionesFacturacion(), Options.Create(ecf ?? OpcionesEcf()), Emision(context, usuario, ecf, emisor));

    public static NotaCreditoService NotasCredito(ApplicationDbContext context, IUsuarioActual usuario, EcfOptions? ecf = null, IEmisorEcf? emisor = null) =>
        new(context, usuario, Emision(context, usuario, ecf, emisor), OpcionesFacturacion(), Options.Create(ecf ?? OpcionesEcf()));

    public static FacturacionService Facturacion(ApplicationDbContext context, IUsuarioActual usuario, IBandejaSalida? bandeja = null) =>
        new(context, usuario, OpcionesFacturacion(), Options.Create(OpcionesEcf()), bandeja);
}
