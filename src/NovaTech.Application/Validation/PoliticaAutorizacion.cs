using NovaTech.Domain.Abstractions;
using NovaTech.Domain.Constants;

namespace NovaTech.Application.Validation;

/// <summary>
/// Control de cuatro ojos sobre las ventas: toda venta queda pendiente hasta que otra persona con
/// <see cref="Permisos.VentasAutorizar"/> la autoriza (se descuenta el inventario y se emite la factura) o la rechaza.
/// </summary>
public static class PoliticaAutorizacion
{
    public const int MotivoLongitudMinima = 5;
    public const int MotivoLongitudMaxima = 500;

    public const string MensajeSinPermiso = "Su rol no permite autorizar ni rechazar ventas.";
    public const string MensajeVentaPropia = "No puede autorizar su propia venta: debe autorizarla otra persona con permiso.";

    public static readonly string MensajeMotivo =
        $"Indique el motivo del rechazo (entre {MotivoLongitudMinima} y {MotivoLongitudMaxima} caracteres).";

    public static bool PuedeRevisar(IUsuarioActual usuario) =>
        usuario.Id is not null && MatrizPermisos.Tiene(usuario.Rol, Permisos.VentasAutorizar);

    /// <summary>Si el usuario puede autorizar la venta de <paramref name="vendedorId"/>; si no, el motivo para mostrarle.</summary>
    public static string? ImpedimentoParaAutorizar(IUsuarioActual usuario, int vendedorId)
    {
        if (!PuedeRevisar(usuario)) return MensajeSinPermiso;
        return usuario.Id == vendedorId ? MensajeVentaPropia : null;
    }

    /// <summary>El motivo sin espacios sobrantes, o <c>null</c> si no cumple la longitud.</summary>
    public static string? NormalizarMotivo(string? motivo)
    {
        var texto = motivo?.Trim();
        return texto is { Length: >= MotivoLongitudMinima and <= MotivoLongitudMaxima } ? texto : null;
    }
}
