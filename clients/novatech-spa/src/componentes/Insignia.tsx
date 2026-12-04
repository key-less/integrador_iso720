import type { ReactNode } from 'react';
import type { EstadoDgii, EstadoFactura, EstadoVenta } from '../api/tipos';
import { TEXTO_ESTADO_DGII, TEXTO_ESTADO_FACTURA, TEXTO_ESTADO_VENTA, texto } from '../formato';

export type TonoInsignia = 'neutro' | 'exito' | 'advertencia' | 'peligro' | 'info';

export function Insignia({ tono = 'neutro', children }: { tono?: TonoInsignia; children: ReactNode }) {
  return <span className={`insignia insignia--${tono}`}>{children}</span>;
}

const TONO_DGII: Record<EstadoDgii, TonoInsignia> = {
  PendienteEnvio: 'neutro',
  EnProceso: 'info',
  Aceptado: 'exito',
  AceptadoCondicional: 'advertencia',
  Rechazado: 'peligro',
};

export function InsigniaDgii({ estado }: { estado: EstadoDgii | string | null | undefined }) {
  const tono = (estado && TONO_DGII[estado as EstadoDgii]) || 'neutro';
  return <Insignia tono={tono}>DGII: {texto(TEXTO_ESTADO_DGII, estado)}</Insignia>;
}

const TONO_FACTURA: Record<EstadoFactura, TonoInsignia> = {
  Emitida: 'info',
  Pagada: 'exito',
  Anulada: 'peligro',
};

export function InsigniaFactura({ estado }: { estado: EstadoFactura | string }) {
  return <Insignia tono={TONO_FACTURA[estado as EstadoFactura] ?? 'neutro'}>{texto(TEXTO_ESTADO_FACTURA, estado)}</Insignia>;
}

const TONO_VENTA: Record<EstadoVenta, TonoInsignia> = {
  Pendiente: 'advertencia',
  Facturada: 'exito',
  Rechazada: 'peligro',
  Anulada: 'neutro',
};

export function InsigniaVenta({ estado }: { estado: EstadoVenta | string }) {
  return <Insignia tono={TONO_VENTA[estado as EstadoVenta] ?? 'neutro'}>{texto(TEXTO_ESTADO_VENTA, estado)}</Insignia>;
}
