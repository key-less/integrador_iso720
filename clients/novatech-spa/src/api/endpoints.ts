import type { ClienteHttp } from './cliente';
import type {
  ClienteApi,
  FacturaApi,
  Paginado,
  ProductoApi,
  TokenRespuesta,
  VentaRespuesta,
  VentaSolicitud,
} from './tipos';

/**
 * Un método por endpoint del contrato (sección 2.2). Las pantallas solo llaman a estas funciones,
 * así el día que cambie una ruta se corrige aquí y en ningún otro lugar.
 */

export function solicitarToken(http: ClienteHttp, email: string, password: string) {
  return http
    .solicitar<TokenRespuesta>('/api/auth/token', { metodo: 'POST', cuerpo: { email, password }, anonima: true })
    .then((r) => r.datos);
}

export interface FiltroProductos {
  q?: string;
  categoriaId?: number;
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

/** 201 = venta nueva; 200 = reintento con la misma claveOperacion (devuelve la venta original). */
export async function crearVenta(http: ClienteHttp, solicitud: VentaSolicitud) {
  const r = await http.post<VentaRespuesta>('/api/ventas', solicitud);
  return { ...r.datos, esReintento: r.datos.esReintento || r.status === 200, ubicacion: r.encabezados.get('Location') };
}

export function obtenerFactura(http: ClienteHttp, id: number, signal?: AbortSignal) {
  return http.get<FacturaApi>(`/api/facturas/${id}`, undefined, signal);
}

export function descargarFacturaPdf(http: ClienteHttp, id: number) {
  return http.descargar(`/api/facturas/${id}/pdf`);
}
