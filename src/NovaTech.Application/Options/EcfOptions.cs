namespace NovaTech.Application.Options;

/// <summary>Configuración de la facturación electrónica (e-CF de la DGII).</summary>
public class EcfOptions
{
    public const string Seccion = "Ecf";

    /// <summary>
    /// Una factura de consumo (E32) por debajo de este monto se informa a la DGII con un resumen (RFCE);
    /// el comprobante completo se conserva en la base de datos del emisor.
    /// </summary>
    public decimal UmbralResumenConsumo { get; set; } = 250_000m;

    public EmisorOptions Emisor { get; set; } = new();
    public CertificadoOptions Certificado { get; set; } = new();
    public SimuladorOptions Simulador { get; set; } = new();
}

/// <summary>Datos fiscales de quien emite. Son ficticios: NovaTech es una empresa de demostración.</summary>
public class EmisorOptions
{
    public string Rnc { get; set; } = "132154789";
    public string RazonSocial { get; set; } = "NovaTech Solutions, SRL";
    public string NombreComercial { get; set; } = "NovaTech";
    public string Direccion { get; set; } = "Av. 27 de Febrero 495, Plaza Central, local 214, Santo Domingo, D.N.";
    public string Telefono { get; set; } = "809-555-0142";
    public string Correo { get; set; } = "facturacion@novatech.com.do";
}

public class CertificadoOptions
{
    /// <summary>Ruta del archivo .pfx/.p12 con el certificado de firma y su clave privada.</summary>
    public string? Ruta { get; set; }

    public string? Password { get; set; }

    /// <summary>
    /// Solo para desarrollo y pruebas: si el archivo no existe se crea un certificado autofirmado.
    /// Un certificado autofirmado no tiene validez ante la DGII.
    /// </summary>
    public bool GenerarSiFalta { get; set; }
}

public class SimuladorOptions
{
    /// <summary>Hace que el emisor simulado rechace todo, para demostrar el flujo de rechazo y reemisión.</summary>
    public bool ForzarRechazo { get; set; }
}
