using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace NovaTech.Domain.Enums;

/// <summary>
/// Texto legible de un valor de enumeración: usa <see cref="DisplayAttribute"/> cuando existe ("Al día",
/// "Crédito") y si no, el nombre del miembro. Lo comparten las vistas, los reportes y las exportaciones,
/// y coincide con lo que muestra <c>Html.GetEnumSelectList</c> en los filtros.
/// </summary>
public static class EnumTexto
{
    public static string Texto(this Enum valor) =>
        valor.GetType().GetField(valor.ToString())?.GetCustomAttribute<DisplayAttribute>()?.GetName() ?? valor.ToString();
}
