import type { ClienteHttp } from './cliente';
import type {
  CategoriaApi,
  ClienteApi,
  ClienteSolicitud,
  EstadoVenta,
  FacturaApi,
  Paginado,
  ProductoApi,
  ProductoSolicitud,
  SolicitudVentaRespuesta,
  TokenRespuesta,
  VentaApi,
  VentaRespuesta,
  VentaResumenApi,
  VentaSolicitud,
} from './tipos';

/**
 * Un método por endpoint del contrato (sección 2.2). Las pantallas solo llaman a estas funciones,
 * así el día que cambie una ruta se corrige aquí y en ningún otro lugar.
 */

/** Canjea el código del login único (emitido por la Web) y su verificador PKCE por un token de acceso. */
export function canjearCodigo(http: ClienteHttp, codigo: string, verificador: string) {
  return http
    .solicitar<TokenRespuesta>('/api/auth/intercambio', { metodo: 'POST', cuerpo: { codigo, verificador }, anonima: true })
    .then((r) => r.datos);
}

/** `Activos` es lo que se puede vender; `Inactivos` son los descontinuados. La API usa `Activos` si se omite. */
export type EstadoProducto = 'Activos' | 'Inactivos' | 'Todos';

/** Sin `BajoMinimo`: revela el nivel de existencia y la API lo reserva a quien tiene `Inventario.Ver`. */
export type ExistenciaProducto = 'Todas' | 'ConStock' | 'Agotados';

export interface FiltroProductos {
  q?: string;
  categoriaId?: number;
  estado?: EstadoProducto;
  existencia?: ExistenciaProducto;
  soloConStock?: boolean;
  pagina?: number;
  tamanoPagina?: number;
}

export function listarProductos(http: ClienteHttp, filtro: FiltroProductos, signal?: AbortSignal) {
  return http.get<Paginado<ProductoApi>>(
    '/api/productos',
    {
      q: filtro.q?.trim(),
      categoriaId: filtro.categoriaId,
      // Los valores por defecto de la API se omiten para no ensuciar la URL.
      estado: filtro.estado && filtro.estado !== 'Activos' ? filtro.estado : undefined,
      existencia: filtro.existencia && filtro.existencia !== 'Todas' ? filtro.existencia : undefined,
      // Solo se envía cuando está activo: "false" filtraría igual que omitirlo y ensucia la URL.
      soloConStock: filtro.soloConStock ? true : undefined,
      pagina: filtro.pagina,
      tamanoPagina: filtro.tamanoPagina,
    },
    signal,
  );
}

export function obtenerProducto(http: ClienteHttp, id: number, signal?: AbortSignal) {
  return http.get<ProductoApi>(`/api/productos/${id}`, undefined, signal);
}

export function buscarClientes(http: ClienteHttp, q: string, pagina = 1, signal?: AbortSignal) {
  return http.get<Paginado<ClienteApi>>('/api/clientes', { q: q.trim(), pagina }, signal);
}

export function obtenerCliente(http: ClienteHttp, id: number, signal?: AbortSignal) {
  return http.get<ClienteApi>(`/api/clientes/${id}`, undefined, signal);
}

export function listarCategorias(http: ClienteHttp, signal?: AbortSignal) {
  return http.get<CategoriaApi[]>('/api/categorias', undefined, signal);
}

/** 201 con el cliente creado. 409 si el documento o el email ya existen; 400 si un campo no es válido. */
export async function crearCliente(http: ClienteHttp, solicitud: ClienteSolicitud) {
  return (await http.post<ClienteApi>('/api/clientes', solicitud)).datos;
}

/** 201 con el producto creado. 409 si el SKU ya existe; 422 si la categoría no sirve o el precio es menor que el costo. */
export async function crearProducto(http: ClienteHttp, solicitud: ProductoSolicitud) {
  return (await http.post<ProductoApi>('/api/productos', solicitud)).datos;
}

/**
 * 202 = venta nueva, pendiente de autorización; 200 = reintento con la misma claveOperacion (devuelve la venta
 * original, en el estado en que esté). Nada se factura ni se descuenta del inventario hasta que se autorice.
 */
export async function solicitarVenta(http: ClienteHttp, solicitud: VentaSolicitud) {
  const r = await http.post<SolicitudVentaRespuesta>('/api/ventas', solicitud);
  return { ...r.datos, esReintento: r.datos.esReintento || r.status === 200 };
}

export interface FiltroVentas {
  estado?: EstadoVenta;
  pagina?: number;
  tamanoPagina?: number;
}

/** Ventas visibles para el usuario: las propias o, con permiso, todas. */
export function listarVentas(http: ClienteHttp, filtro: FiltroVentas, signal?: AbortSignal) {
  return http.get<Paginado<VentaResumenApi>>(
    '/api/ventas',
    { estado: filtro.estado, pagina: filtro.pagina, tamanoPagina: filtro.tamanoPagina },
    signal,
  );
}

export function obtenerVenta(http: ClienteHttp, id: number, signal?: AbortSignal) {
  return http.get<VentaApi>(`/api/ventas/${id}`, undefined, signal);
}

/**
 * Autoriza la venta pendiente de otra persona: la factura, descuenta el inventario y emite el e-CF.
 * `totalConfirmado` es el total que vio quien autoriza; si el precio cambió, el servidor responde 409.
 */
export async function autorizarVenta(http: ClienteHttp, id: number, totalConfirmado: number) {
  return (await http.post<VentaRespuesta>(`/api/ventas/${id}/autorizar`, { totalConfirmado })).datos;
}

/** Rechaza una venta pendiente con un motivo; el rechazo es definitivo. */
export async function rechazarVenta(http: ClienteHttp, id: number, motivo: string) {
  return (await http.post<VentaApi>(`/api/ventas/${id}/rechazar`, { motivo })).datos;
}

export function obtenerFactura(http: ClienteHttp, id: number, signal?: AbortSignal) {
  return http.get<FacturaApi>(`/api/facturas/${id}`, undefined, signal);
}

export function descargarFacturaPdf(http: ClienteHttp, id: number) {
  return http.descargar(`/api/facturas/${id}/pdf`);
}
