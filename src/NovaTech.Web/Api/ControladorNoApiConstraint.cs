using Microsoft.AspNetCore.Routing;

namespace NovaTech.Web.Api;

/// <summary>Evita que la ruta MVC convencional intercepte URL /api cuando un verbo no coincide.</summary>
public sealed class ControladorNoApiConstraint : IRouteConstraint
{
    public bool Match(HttpContext? httpContext, IRouter? route, string routeKey, RouteValueDictionary values,
        RouteDirection routeDirection) =>
        !string.Equals(values[routeKey]?.ToString(), "api", StringComparison.OrdinalIgnoreCase);
}
