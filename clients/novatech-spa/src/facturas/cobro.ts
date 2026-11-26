import type { FacturaApi, NotaCreditoApi, PagoApi } from '../api/tipos';

/**
 * Situación de cobro de una factura, calculada en el cliente solo para mostrarla (igual que la columna
 * "Antigüedad" de cualquier software de cuentas por cobrar). El estado oficial de la CxC lo lleva el servidor.
 */
export type SituacionCobro =
  | { tipo: 'anulada' }
  | { tipo: 'pagada' }
  | { tipo: 'contado' }
  | { tipo: 'alDia'; diasParaVencer: number }
  | { tipo: 'venceHoy' }
  | { tipo: 'vencida'; diasVencida: number };

const MS_POR_DIA = 86_400_000;

/** Fecha local a medianoche, para contar días calendario sin que la hora o el huso corran el resultado. */
function soloFecha(valor: string | Date): number {
  const d = typeof valor === 'string' ? new Date(/^\d{4}-\d{2}-\d{2}$/.test(valor) ? `${valor}T00:00:00` : valor) : valor;
  return new Date(d.getFullYear(), d.getMonth(), d.getDate()).getTime();
}

export function situacionCobro(
  factura: Pick<FacturaApi, 'estado' | 'saldoPendiente' | 'fechaVencimiento'>,
  hoy: Date = new Date(),
): SituacionCobro {
  if (factura.estado === 'Anulada') return { tipo: 'anulada' };
  // Comparar con medio centavo evita que un residuo de redondeo deje "pendiente" una factura saldada.
  if (factura.estado === 'Pagada' || factura.saldoPendiente < 0.005) return { tipo: 'pagada' };
  if (!factura.fechaVencimiento) return { tipo: 'contado' };
  const dias = Math.round((soloFecha(factura.fechaVencimiento) - soloFecha(hoy)) / MS_POR_DIA);
  if (dias > 0) return { tipo: 'alDia', diasParaVencer: dias };
  if (dias === 0) return { tipo: 'venceHoy' };
  return { tipo: 'vencida', diasVencida: -dias };
}

/** Tramo de antigüedad de saldos (Corriente, 1-30, 31-60, 61-90, más de 90), el mismo que usa el reporte del servidor. */
export function tramoAntiguedad(diasVencida: number): string {
  if (diasVencida <= 0) return 'Corriente';
  if (diasVencida <= 30) return '1-30 días';
  if (diasVencida <= 60) return '31-60 días';
  if (diasVencida <= 90) return '61-90 días';
  return 'Más de 90 días';
}

const centavos = (monto: number | undefined) => Math.round((monto ?? 0) * 100);

/** Monto de una nota de crédito (campo `monto` del contrato). */
export function montoNotaCredito(nota: NotaCreditoApi): number {
  return nota.monto ?? 0;
}

export interface ResumenCobro {
  total: number;
  cobrado: number;
  acreditado: number;
  saldoPendiente: number;
  /**
   * Verdadero si total − cobros − notas de crédito = saldo pendiente. Si no cuadra, la pantalla lo avisa:
   * en un sistema de facturación un descuadre nunca se esconde. Puede no cuadrar de forma legítima cuando una
   * nota de crédito sobre una factura ya pagada genera saldo a favor (el saldo no baja de cero).
   */
  cuadra: boolean;
}

/** Cuadre de la factura en centavos enteros, para no arrastrar errores de coma flotante. */
export function resumenCobro(
  factura: Pick<FacturaApi, 'total' | 'saldoPendiente' | 'pagos' | 'notasCredito'> &
    Partial<Pick<FacturaApi, 'estado' | 'metodoPago'>>,
): ResumenCobro {
  const totalC = centavos(factura.total);
  const pagosC = (factura.pagos ?? []).reduce((s, p: PagoApi) => s + centavos(p.monto), 0);
  const acreditadoC = (factura.notasCredito ?? []).reduce((s, n) => s + centavos(montoNotaCredito(n)), 0);
  const saldoC = centavos(factura.saldoPendiente);
  // Las ventas de contado se contabilizan con su método de pago en la venta y no como cobros de CxC.
  // Una factura pagada de contado sin recibos de CxC ya tiene el total saldado.
  const cobradoC =
    pagosC === 0 && factura.estado === 'Pagada' && factura.metodoPago !== undefined && factura.metodoPago !== 'Credito'
      ? totalC
      : pagosC;
  const esperadoC = Math.max(0, totalC - cobradoC - acreditadoC);
  return {
    total: totalC / 100,
    cobrado: cobradoC / 100,
    acreditado: acreditadoC / 100,
    saldoPendiente: saldoC / 100,
    cuadra: esperadoC === saldoC,
  };
}

/** Nombre de archivo seguro para el PDF (el número de factura podría traer caracteres no válidos en Windows). */
export function nombreArchivoPdf(factura: Pick<FacturaApi, 'numeroFactura' | 'encf'>): string {
  const base = [factura.numeroFactura, factura.encf].filter(Boolean).join('_') || 'factura';
  return `${base.replace(/[^A-Za-z0-9_-]+/g, '-')}.pdf`;
}

/**
 * Entrega un Blob al usuario como descarga. El PDF se pide con fetch (con el Bearer), no con un enlace
 * directo: un `<a href>` a la API no llevaría el token y recibiría 401.
 */
export function guardarBlob(blob: Blob, nombre: string): void {
  const url = URL.createObjectURL(blob);
  try {
    const enlace = document.createElement('a');
    enlace.href = url;
    enlace.download = nombre;
    enlace.rel = 'noopener';
    document.body.appendChild(enlace);
    enlace.click();
    enlace.remove();
  } finally {
    // Se libera en el siguiente ciclo: revocar de inmediato cancela la descarga en algunos navegadores.
    setTimeout(() => URL.revokeObjectURL(url), 0);
  }
}

/** Solo se enlaza la consulta de la DGII si es una URL https (evita `javascript:` u otros esquemas). */
export function urlSegura(valor: string | null | undefined): string | null {
  if (!valor) return null;
  try {
    const url = new URL(valor);
    return url.protocol === 'https:' ? url.toString() : null;
  } catch {
    return null;
  }
}
