import type { EstadoDgii, EstadoFactura, EstadoVenta, MetodoPago, TipoComprobante, TipoDocumento } from './api/tipos';

const moneda = new Intl.NumberFormat('es-DO', {
  style: 'currency',
  currency: 'DOP',
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
});

/**
 * Formatea un monto en pesos dominicanos. Se fija el prefijo "RD$" a mano porque, según la versión de ICU
 * del navegador, `es-DO` puede mostrar "DOP" o "RD$"; en una factura tiene que verse siempre igual.
 */
export function formatoMoneda(valor: number | null | undefined): string {
  const numero = typeof valor === 'number' && Number.isFinite(valor) ? valor : 0;
  const partes = moneda.formatToParts(Math.abs(numero));
  const cifra = partes
    .filter((p) => p.type !== 'currency' && p.type !== 'literal')
    .map((p) => p.value)
    .join('');
  return `${numero < 0 ? '-' : ''}RD$${cifra}`;
}

const fecha = new Intl.DateTimeFormat('es-DO', { day: '2-digit', month: '2-digit', year: 'numeric' });
const fechaHora = new Intl.DateTimeFormat('es-DO', {
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
});

function aFecha(valor: string | null | undefined): Date | null {
  if (!valor) return null;
  // "2026-11-21" sin hora se interpreta como medianoche local, no UTC (evita que aparezca el día anterior).
  const d = /^\d{4}-\d{2}-\d{2}$/.test(valor) ? new Date(`${valor}T00:00:00`) : new Date(valor);
  return Number.isNaN(d.getTime()) ? null : d;
}

export function formatoFecha(valor: string | null | undefined): string {
  const d = aFecha(valor);
  return d ? fecha.format(d) : '—';
}

export function formatoFechaHora(valor: string | null | undefined): string {
  const d = aFecha(valor);
  return d ? fechaHora.format(d) : '—';
}

export const TEXTO_METODO_PAGO: Record<MetodoPago, string> = {
  Efectivo: 'Efectivo',
  Tarjeta: 'Tarjeta',
  Transferencia: 'Transferencia',
  Credito: 'Crédito',
};

export const TEXTO_TIPO_DOCUMENTO: Record<TipoDocumento, string> = {
  RNC: 'RNC',
  Cedula: 'Cédula',
  Pasaporte: 'Pasaporte',
};

export const TEXTO_TIPO_COMPROBANTE: Record<TipoComprobante, string> = {
  CreditoFiscal: 'E31 · Crédito fiscal',
  Consumo: 'E32 · Consumo',
  NotaCredito: 'E34 · Nota de crédito',
};

export const TEXTO_ESTADO_DGII: Record<EstadoDgii, string> = {
  PendienteEnvio: 'Pendiente de envío',
  EnProceso: 'En proceso',
  Aceptado: 'Aceptado',
  AceptadoCondicional: 'Aceptado condicional',
  Rechazado: 'Rechazado',
};

export const TEXTO_ESTADO_FACTURA: Record<EstadoFactura, string> = {
  Emitida: 'Emitida',
  Pagada: 'Pagada',
  Anulada: 'Anulada',
};

export const TEXTO_ESTADO_VENTA: Record<EstadoVenta, string> = {
  Pendiente: 'Pendiente de autorización',
  Facturada: 'Facturada',
  Rechazada: 'Rechazada',
  Anulada: 'Anulada',
};

/** Busca el texto de un enum y, si la API trajo un valor nuevo, lo muestra tal cual en vez de romperse. */
export function texto<T extends string>(tabla: Record<T, string>, valor: string | null | undefined): string {
  if (!valor) return '—';
  return (tabla as Record<string, string>)[valor] ?? valor;
}
