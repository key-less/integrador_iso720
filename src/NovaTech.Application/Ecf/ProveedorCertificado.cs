using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Options;
using NovaTech.Application.Options;

namespace NovaTech.Application.Ecf;

public interface IProveedorCertificado
{
    /// <summary>Certificado de firma con su clave privada.</summary>
    X509Certificate2 Obtener();
}

/// <summary>
/// Entrega el certificado con que se firman los e-CF. Lo lee del archivo configurado y, solo si
/// <see cref="CertificadoOptions.GenerarSiFalta"/> está activo (desarrollo y pruebas), crea uno autofirmado.
/// La contraseña nunca se escribe en mensajes de error ni en logs.
/// </summary>
public sealed class ProveedorCertificado : IProveedorCertificado, IDisposable
{
    private const int BitsClave = 2048;

    private readonly CertificadoOptions _opciones;
    private readonly Lazy<X509Certificate2> _certificado;

    public ProveedorCertificado(IOptions<EcfOptions> opciones)
    {
        _opciones = opciones.Value.Certificado;
        _certificado = new Lazy<X509Certificate2>(Cargar, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public X509Certificate2 Obtener() => _certificado.Value;

    private X509Certificate2 Cargar()
    {
        var ruta = _opciones.Ruta;
        if (!string.IsNullOrWhiteSpace(ruta) && File.Exists(ruta))
        {
            return ConClavePrivada(Importar(File.ReadAllBytes(ruta), _opciones.Password));
        }

        if (!_opciones.GenerarSiFalta)
        {
            throw new InvalidOperationException(
                $"No hay certificado de firma. Configure {EcfOptions.Seccion}:Certificado:Ruta y {EcfOptions.Seccion}:Certificado:Password.");
        }

        var pfx = GenerarAutofirmado(_opciones.Password);
        if (!string.IsNullOrWhiteSpace(ruta))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(ruta))!);
            File.WriteAllBytes(ruta, pfx);
        }

        return Importar(pfx, _opciones.Password);
    }

    private static byte[] GenerarAutofirmado(string? password)
    {
        using var clave = RSA.Create(BitsClave);
        var solicitud = new CertificateRequest(
            "CN=NovaTech Solutions SRL (CERTIFICADO DE PRUEBAS), O=NovaTech Solutions SRL, C=DO",
            clave, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        solicitud.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation, critical: true));

        using var certificado = solicitud.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(2));
        return certificado.Export(X509ContentType.Pfx, password);
    }

    private static X509Certificate2 Importar(byte[] pfx, string? password)
    {
#if NET9_0_OR_GREATER
        return X509CertificateLoader.LoadPkcs12(pfx, password, X509KeyStorageFlags.EphemeralKeySet);
#else
        return new X509Certificate2(pfx, password, X509KeyStorageFlags.EphemeralKeySet);
#endif
    }

    private static X509Certificate2 ConClavePrivada(X509Certificate2 certificado) =>
        certificado.HasPrivateKey
            ? certificado
            : throw new InvalidOperationException("El certificado de firma configurado no incluye la clave privada.");

    public void Dispose()
    {
        if (_certificado.IsValueCreated) _certificado.Value.Dispose();
    }
}
