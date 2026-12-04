using System.Text.Json.Serialization;
using NovaTech.Domain.Enums;

namespace NovaTech.Web.Api.Contratos;

/// <summary>Página de resultados.</summary>
public sealed record PaginaApi<T>
{
    public required IReadOnlyList<T> Items { get; init; }

    /// <summary>Página devuelta (empieza en 1).</summary>
    /// <example>1</example>
    public int Pagina { get; init; }

    /// <example>10</example>
    public int TamanoPagina { get; init; }

    /// <example>3</example>
    public int TotalPaginas { get; init; }

    /// <example>27</example>
    public int TotalRegistros { get; init; }
}

/// <summary>Producto del catálogo. El costo no se expone: es un dato interno.</summary>
public sealed record ProductoApi
{
    /// <example>12</example>
    public int Id { get; init; }

    /// <summary>Código SKU.</summary>
    /// <example>RAM-DDR5-32</example>
    public required string Sku { get; init; }

    /// <example>Memoria RAM DDR5 32 GB</example>
    public required string Nombre { get; init; }

    /// <example>Kit 2x16 GB 5600 MHz</example>
    public string? Descripcion { get; init; }

    /// <example>Componentes</example>
    public required string Categoria { get; init; }

    /// <summary>Precio de venta sin ITBIS, en pesos dominicanos.</summary>
    /// <example>8500.00</example>
    public decimal Precio { get; init; }

    /// <summary>Hay al menos una unidad en existencia.</summary>
    /// <example>true</example>
    public bool Disponible { get; init; }

    /// <summary>Existencia disponible. Solo para quien tiene <c>Inventario.Ver</c>; el punto de venta no la recibe.</summary>
    /// <example>14</example>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Stock { get; init; }

    /// <summary>Solo para quien tiene <c>Inventario.Ver</c>.</summary>
    /// <example>5</example>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? StockMinimo { get; init; }

    /// <summary>Falso si el producto fue descontinuado (solo aparece al consultarlo por id).</summary>
    /// <example>true</example>
    public bool Activo { get; init; }
}

/// <summary>Cliente con su situación de crédito al momento de la consulta.</summary>
public sealed record ClienteApi
{
    /// <example>7</example>
    public int Id { get; init; }

    /// <example>RNC</example>
    public TipoDocumento TipoDocumento { get; init; }

    /// <example>131246753</example>
    public required string NumeroDocumento { get; init; }

    /// <example>Distribuidora Caribe</example>
    public required string Nombre { get; init; }

    /// <example>Distribuidora Caribe, SRL</example>
    public string? RazonSocial { get; init; }

    /// <example>compras@caribe.com.do</example>
    public required string Email { get; init; }

    /// <example>809-555-0110</example>
    public required string Telefono { get; init; }

    /// <example>Av. Winston Churchill 1099, Santo Domingo</example>
    public string? Direccion { get; init; }

    /// <example>250000.00</example>
    public decimal LimiteCredito { get; init; }

    /// <summary>Suma de las cuentas por cobrar abiertas.</summary>
    /// <example>35400.00</example>
    public decimal SaldoPendiente { get; init; }

    /// <summary>Límite menos saldo pendiente (nunca negativo).</summary>
    /// <example>214600.00</example>
    public decimal CreditoDisponible { get; init; }

    /// <summary>Si es verdadero, la venta a crédito se rechaza hasta que se ponga al día.</summary>
    /// <example>false</example>
    public bool TieneCuentasVencidas { get; init; }

    /// <summary>Comprobante que recibe: <c>CreditoFiscal</c> (E31) con RNC, <c>Consumo</c> (E32) en otro caso.</summary>
    /// <example>CreditoFiscal</example>
    public TipoEcf TipoComprobante { get; init; }
}

/// <summary>Categoría activa, para elegirla al registrar un producto.</summary>
public sealed record CategoriaApi
{
    /// <example>3</example>
    public int Id { get; init; }

    /// <example>Componentes</example>
    public required string Nombre { get; init; }
}
