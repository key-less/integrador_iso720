namespace NovaTech.Web.Security;

/// <summary>Dirección de la SPA (cliente consumidor de la API) leída de <c>Spa:Url</c>.</summary>
public static class ConfiguracionSpa
{
    public const string Clave = "Spa:Url";
    public const string RutaIntegrada = "/punto-de-venta/";

    public static string? UrlPublica(IConfiguration configuracion) =>
        string.IsNullOrWhiteSpace(configuracion[Clave]) ? RutaIntegrada : Url(configuracion)?.AbsoluteUri;

    /// <returns>La URL https absoluta terminada en <c>/</c>, o <c>null</c> si no está configurada o no es https.</returns>
    public static Uri? Url(IConfiguration configuracion) =>
        Uri.TryCreate(configuracion[Clave], UriKind.Absolute, out var url) && url.Scheme == Uri.UriSchemeHttps
            ? new Uri(url.GetLeftPart(UriPartial.Path).TrimEnd('/') + "/")
            : null;
}
