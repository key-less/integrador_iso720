using NovaTech.Application.DTOs;
using NovaTech.Domain.Constants;

namespace NovaTech.Web.Api.Contratos;

/// <summary>
/// Traducción de los DTOs de Application a los contratos públicos de la API. Mantenerla aparte permite que las
/// pantallas MVC cambien sus DTOs sin romper a los clientes de la API (y viceversa).
/// </summary>
public static class MapeosApi
{
    public static UsuarioApi AUsuario(UsuarioAutenticadoDto u) => new()
    {
        Id = u.Id,
        Nombre = u.NombreCompleto,
        Email = u.Email,
        Rol = u.Rol,
        Permisos = MatrizPermisos.PermisosDe(u.Rol).Order(StringComparer.Ordinal).ToList()
    };

    public static PaginaApi<TDestino> APagina<TOrigen, TDestino>(ResultadoPaginado<TOrigen> pagina, Func<TOrigen, TDestino> mapeo) => new()
    {
        Items = pagina.Items.Select(mapeo).ToList(),
        Pagina = pagina.PaginaActual,
        TamanoPagina = pagina.TamanoPagina,
        TotalPaginas = pagina.TotalPaginas,
        TotalRegistros = pagina.TotalRegistros
    };

    /// <param name="verExistencias">Solo quien tiene <c>Inventario.Ver</c> recibe las cantidades; el punto de venta solo sabe si hay existencia.</param>
    public static ProductoApi AProducto(ProductoConsultaDto p, bool verExistencias) => new()
    {
        Id = p.Id,
        Sku = p.CodigoSKU,
        Nombre = p.Nombre,
        Descripcion = p.Descripcion,
        Categoria = p.Categoria,
        Precio = p.PrecioUnitario,
        Disponible = p.Stock > 0,
        Stock = verExistencias ? p.Stock : null,
        StockMinimo = verExistencias ? p.StockMinimo : null,
        Activo = p.Activo
    };

    public static VentaResumenApi AVentaResumen(VentaListItemDto v) => new()
    {
        Id = v.Id,
        NumeroVenta = v.NumeroVenta,
        Fecha = v.FechaVenta,
        Estado = v.EstadoVenta,
        Cliente = v.Cliente,
        Vendedor = v.Vendedor,
        MetodoPago = v.MetodoPago,
        Total = v.TotalGeneral,
        NumeroFactura = v.NumeroFactura
    };

    public static VentaApi AVenta(VentaDetalleDto v, bool puedeAutorizar, bool puedeRechazar) => new()
    {
        Id = v.Id,
        NumeroVenta = v.NumeroVenta,
        Fecha = v.FechaVenta,
        Estado = v.EstadoVenta,
        Cliente = new ClienteFacturaApi { Id = v.ClienteId, Nombre = v.Cliente, Documento = v.DocumentoCliente },
        Vendedor = v.Vendedor,
        MetodoPago = v.MetodoPago,
        DiasCredito = v.DiasCredito,
        Lineas = v.Lineas.Select(l => new LineaVentaApi
        {
            ProductoId = l.ProductoId,
            Sku = l.CodigoSKU,
            Producto = l.Producto,
            Cantidad = l.Cantidad,
            PrecioUnitario = l.PrecioUnitario,
            DescuentoPorcentaje = l.DescuentoPorcentaje,
            Total = l.SubTotalLinea
        }).ToList(),
        SubTotal = v.SubTotal,
        DescuentoTotal = v.DescuentoTotal,
        Itbis = v.ImpuestoTotal,
        Total = v.TotalGeneral,
        RevisadaPor = v.RevisadaPor,
        FechaRevision = v.FechaRevision,
        MotivoRechazo = v.MotivoRechazo,
        FacturaId = v.FacturaId,
        NumeroFactura = v.NumeroFactura,
        PuedeAutorizar = puedeAutorizar,
        PuedeRechazar = puedeRechazar
    };

    public static ClienteApi ACliente(ClienteConsultaDto c) => new()
    {
        Id = c.Id,
        TipoDocumento = c.TipoDocumento,
        NumeroDocumento = c.NumeroDocumento,
        Nombre = c.NombreCompleto,
        RazonSocial = c.RazonSocial,
        Email = c.Email,
        Telefono = c.Telefono,
        Direccion = c.Direccion,
        LimiteCredito = c.LimiteCredito,
        SaldoPendiente = c.SaldoPendiente,
        CreditoDisponible = c.CreditoDisponible,
        TieneCuentasVencidas = c.TieneCuentasVencidas,
        TipoComprobante = c.TipoComprobante
    };

    /// <summary>
    /// Convierte la solicitud ya validada en el modelo que consume <see cref="NovaTech.Application.Interfaces.IEmisionService"/>,
    /// el mismo que llena el formulario MVC: así la API y las pantallas pasan por las mismas reglas de negocio.
    /// </summary>
    public static VentaCreateViewModel AVenta(SolicitudVenta s) => new()
    {
        ClaveOperacion = s.ClaveOperacion ?? Guid.Empty,
        ClienteId = s.ClienteId ?? 0,
        MetodoPago = s.MetodoPago ?? default,
        DiasCredito = s.DiasCredito ?? 30,
        Lineas = (s.Lineas ?? []).Select(l => new VentaLineaViewModel
        {
            ProductoId = l.ProductoId,
            Cantidad = l.Cantidad,
            DescuentoPorcentaje = l.DescuentoPorcentaje
        }).ToList()
    };

    /// <summary>Convierte la solicitud ya validada en el modelo del formulario MVC: la API y la pantalla comparten reglas.</summary>
    public static ClienteCreateViewModel ACliente(SolicitudCliente s) => new()
    {
        TipoDocumento = s.TipoDocumento,
        NumeroDocumento = s.NumeroDocumento!.Trim(),
        NombreCompleto = s.Nombre!.Trim(),
        RazonSocial = string.IsNullOrWhiteSpace(s.RazonSocial) ? null : s.RazonSocial.Trim(),
        Email = s.Email!.Trim(),
        Telefono = s.Telefono!.Trim(),
        Direccion = string.IsNullOrWhiteSpace(s.Direccion) ? null : s.Direccion.Trim(),
        LimiteCredito = s.LimiteCredito
    };

    public static ProductoCreateViewModel AProducto(SolicitudProducto s) => new()
    {
        CategoriaId = s.CategoriaId ?? 0,
        CodigoSKU = s.Sku!.Trim(),
        Nombre = s.Nombre!.Trim(),
        Descripcion = string.IsNullOrWhiteSpace(s.Descripcion) ? null : s.Descripcion.Trim(),
        PrecioUnitario = s.Precio ?? 0m,
        CostoUnitario = s.Costo ?? 0m,
        StockMinimo = s.StockMinimo ?? 5
    };

    public static FacturaApi AFactura(FacturaDetalleDto f, int clienteId)
    {
        var d = f.Documento;
        return new FacturaApi
        {
            Id = f.Id,
            NumeroFactura = f.NumeroFactura,
            Encf = f.NCF,
            TipoComprobante = f.Comprobante?.Tipo,
            FechaEmision = d.FechaEmision,
            FechaVencimiento = d.FechaVencimientoPago ?? d.FechaEmision.Date,
            Estado = f.EstadoFactura,
            MetodoPago = f.MetodoPago,
            Cliente = new ClienteFacturaApi { Id = clienteId, Nombre = d.Cliente, Documento = d.DocumentoCliente },
            Vendedor = d.Vendedor,
            Lineas = d.Lineas.Select(l => new LineaFacturaApi
            {
                Producto = l.Descripcion,
                Sku = l.CodigoSKU,
                Cantidad = l.Cantidad,
                PrecioUnitario = l.PrecioUnitario,
                Descuento = l.Descuento,
                Itbis = l.Itbis,
                Total = l.Importe
            }).ToList(),
            SubTotal = d.SubTotal,
            DescuentoTotal = d.DescuentoTotal,
            Itbis = d.Itbis,
            Total = d.Total,
            SaldoPendiente = f.SaldoPendiente ?? 0m,
            Comprobante = f.Comprobante is null
                ? null
                : new ComprobanteApi
                {
                    Encf = f.Comprobante.ENcf,
                    EstadoDgii = f.Comprobante.Estado,
                    TrackId = f.Comprobante.TrackId,
                    CodigoSeguridad = d.CodigoSeguridad,
                    FechaFirma = d.FechaFirma,
                    UrlConsulta = d.UrlConsulta
                },
            Pagos = f.Pagos.Select(p => new PagoApi { Fecha = p.Fecha, Monto = p.Monto, MetodoPago = p.MetodoPago, Referencia = p.Referencia, Usuario = p.Usuario }).ToList(),
            NotasCredito = f.Notas.Select(n => new NotaCreditoApi
            {
                Id = n.Id,
                NumeroNota = n.NumeroNota,
                Encf = n.NCF,
                Fecha = n.Fecha,
                Monto = n.Monto,
                EsTotal = n.EsTotal,
                Motivo = n.Motivo
            }).ToList()
        };
    }
}
