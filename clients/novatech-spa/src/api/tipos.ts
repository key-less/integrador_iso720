/**
 * Tipos del contrato JSON de la API REST de NovaTech (sección 2.2 del diseño de la Parte 3).
 * Se escriben a mano, a partir del contrato, para que el cliente no dependa de que la API esté
 * levantada al compilar. JSON en camelCase y enums como string, igual que en el servidor.
 */

export type MetodoPago = 'Efectivo' | 'Tarjeta' | 'Transferencia' | 'Credito';
export type TipoDocumento = 'RNC' | 'Cedula' | 'Pasaporte';
export type TipoComprobante = 'CreditoFiscal' | 'Consumo' | 'NotaCredito';
export type EstadoFactura = 'Emitida' | 'Pagada' | 'Anulada';
export type EstadoDgii = 'PendienteEnvio' | 'EnProceso' | 'Aceptado' | 'AceptadoCondicional' | 'Rechazado';
/** Pendiente = espera la autorización de otra persona con permiso; al autorizarse se factura. */
export type EstadoVenta = 'Pendiente' | 'Facturada' | 'Anulada' | 'Rechazada';

/** Códigos de rechazo de una venta (`MotivoRechazoVenta` en el servidor). */
export type MotivoRechazoVenta =
  | 'Ninguno'
  | 'Validacion'
  | 'ClienteNoDisponible'
  | 'ProductoNoDisponible'
  | 'StockInsuficiente'
  | 'CreditoNoPermitido'
  | 'DescuentoNoPermitido'
  | 'Concurrencia'
  | 'SecuenciaAgotada'
  | 'ErrorEmision'
  | 'AutorizacionNoPermitida';

export interface UsuarioApi {
  id: number;
  nombre: string;
  email: string;
  rol: string;
  permisos: string[];
}

/** Respuesta de `POST /api/auth/intercambio` (y de `POST /api/auth/token`). */
export interface TokenRespuesta {
  accessToken: string;
  tokenType: 'Bearer';
  /** Vida del token en segundos (30 minutos en el servidor). */
  expiraEn: number;
  usuario: UsuarioApi;
}

export interface Paginado<T> {
  items: T[];
  pagina: number;
  tamanoPagina: number;
  totalPaginas: number;
  totalRegistros: number;
}

/**
 * Producto tal como lo expone la API. El costo no viaja: es un dato interno. La cantidad en existencia
 * tampoco se usa en el punto de venta: solo si hay existencia (`disponible`).
 */
export interface ProductoApi {
  id: number;
  sku: string;
  nombre: string;
  descripcion: string | null;
  categoria: string | null;
  precio: number;
  disponible: boolean;
  activo: boolean;
}

export interface ClienteApi {
  id: number;
  tipoDocumento: TipoDocumento;
  numeroDocumento: string;
  nombre: string;
  razonSocial: string | null;
  email: string | null;
  telefono: string | null;
  direccion: string | null;
  limiteCredito: number;
  saldoPendiente: number;
  creditoDisponible: number;
  tieneCuentasVencidas: boolean;
  tipoComprobante: TipoComprobante;
}

/** Categoría activa (`GET /api/categorias`). */
export interface CategoriaApi {
  id: number;
  nombre: string;
}

/** Cuerpo de `POST /api/clientes`. */
export interface ClienteSolicitud {
  tipoDocumento: TipoDocumento;
  numeroDocumento: string;
  nombre: string;
  razonSocial?: string;
  email: string;
  telefono: string;
  direccion?: string;
  limiteCredito: number;
}

/** Cuerpo de `POST /api/productos`. El producto nace con existencia 0. */
export interface ProductoSolicitud {
  categoriaId: number;
  sku: string;
  nombre: string;
  descripcion?: string;
  precio: number;
  costo: number;
  stockMinimo: number;
}

export interface LineaVentaSolicitud {
  productoId: number;
  cantidad: number;
  descuentoPorcentaje: number;
}

/** Cuerpo de `POST /api/ventas`. */
export interface VentaSolicitud {
  /** Clave de idempotencia: la misma clave en un reintento devuelve la venta original (200, esReintento). */
  claveOperacion: string;
  clienteId: number;
  metodoPago: MetodoPago;
  diasCredito?: number;
  lineas: LineaVentaSolicitud[];
}

/** Respuesta 202/200 de `POST /api/ventas`: la venta queda pendiente de autorización, sin factura. */
export interface SolicitudVentaRespuesta {
  ventaId: number;
  numeroVenta: string;
  estado: EstadoVenta;
  total: number;
  esReintento: boolean;
  mensaje: string;
}

/** Venta en el listado de `GET /api/ventas`. */
export interface VentaResumenApi {
  id: number;
  numeroVenta: string;
  fecha: string;
  estado: EstadoVenta;
  cliente: string;
  vendedor: string;
  metodoPago: MetodoPago | null;
  total: number;
  numeroFactura: string | null;
}

export interface LineaVentaApi {
  productoId: number;
  sku: string;
  producto: string;
  cantidad: number;
  precioUnitario: number;
  descuentoPorcentaje: number;
  total: number;
}

/** Respuesta de `GET /api/ventas/{id}` y de `POST /api/ventas/{id}/rechazar`. */
export interface VentaApi {
  id: number;
  numeroVenta: string;
  fecha: string;
  estado: EstadoVenta;
  cliente: { id: number; nombre: string; documento: string };
  vendedor: string;
  metodoPago: MetodoPago;
  diasCredito: number;
  lineas: LineaVentaApi[];
  subTotal: number;
  descuentoTotal: number;
  itbis: number;
  total: number;
  revisadaPor: string | null;
  fechaRevision: string | null;
  motivoRechazo: string | null;
  facturaId: number | null;
  numeroFactura: string | null;
  /** Calculados por el servidor para el usuario actual: nadie autoriza su propia venta. */
  puedeAutorizar: boolean;
  puedeRechazar: boolean;
}

/** Respuesta 200 de `POST /api/ventas/{id}/autorizar`: la venta quedó facturada. */
export interface VentaRespuesta {
  ventaId: number;
  numeroVenta: string;
  facturaId: number;
  numeroFactura: string;
  encf: string | null;
  total: number;
  estadoDgii: EstadoDgii | null;
  esReintento: boolean;
  mensaje: string;
}

export interface LineaFacturaApi {
  producto: string;
  sku: string;
  cantidad: number;
  precioUnitario: number;
  descuento: number;
  itbis: number;
  total: number;
}

export interface ComprobanteApi {
  encf: string | null;
  estadoDgii: EstadoDgii | null;
  trackId: string | null;
  codigoSeguridad: string | null;
  fechaFirma: string | null;
  urlConsulta: string | null;
}

/** Pago aplicado a la factura (`PagoApi` del servidor). */
export interface PagoApi {
  fecha: string;
  monto: number;
  metodoPago: MetodoPago;
  referencia: string | null;
  usuario: string | null;
}

/** Nota de crédito que modifica la factura (`NotaCreditoApi` del servidor). */
export interface NotaCreditoApi {
  id: number;
  numeroNota: string;
  encf: string | null;
  fecha: string;
  monto: number;
  esTotal: boolean;
  motivo: string;
}

/** Respuesta de `GET /api/facturas/{id}`. */
export interface FacturaApi {
  id: number;
  numeroFactura: string;
  encf: string | null;
  /** Nulo mientras la factura no tiene comprobante electrónico. */
  tipoComprobante: TipoComprobante | null;
  fechaEmision: string;
  fechaVencimiento: string | null;
  estado: EstadoFactura;
  metodoPago: MetodoPago;
  cliente: { id: number; nombre: string; documento: string };
  vendedor: string;
  lineas: LineaFacturaApi[];
  subTotal: number;
  descuentoTotal: number;
  itbis: number;
  total: number;
  saldoPendiente: number;
  comprobante: ComprobanteApi | null;
  pagos: PagoApi[];
  notasCredito: NotaCreditoApi[];
}

/** `application/problem+json` (RFC 9457) tal como lo emite la API, con las extensiones `codigo` y `traceId`. */
export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  traceId?: string;
  codigo?: MotivoRechazoVenta | string;
  /** Solo en `ValidationProblemDetails` (400): campo → mensajes. */
  errors?: Record<string, string[]>;
}
