import { describe, expect, it } from 'vitest';
import type { NotaCreditoApi, PagoApi } from '../api/tipos';
import { FACTURA } from '../test/apiFalsa';
import { nombreArchivoPdf, resumenCobro, situacionCobro, tramoAntiguedad, urlSegura } from './cobro';
import { formatoMoneda } from '../formato';

const hoy = new Date(2026, 10, 21, 15, 30); // 21/11/2026 a media tarde: la hora no debe correr el conteo de días.

const pago = (monto: number): PagoApi => ({ fecha: '2026-11-21T00:00:00Z', monto, metodoPago: 'Efectivo', referencia: null, usuario: null });
const nota = (monto: number): NotaCreditoApi => ({ id: 1, numeroNota: 'NC-1', encf: null, fecha: '2026-11-21T00:00:00Z', monto, esTotal: false, motivo: 'Devolución' });

describe('situacionCobro', () => {
  it('distingue anulada, saldada y contado pendiente', () => {
    expect(situacionCobro({ estado: 'Anulada', saldoPendiente: 100, fechaVencimiento: null }, hoy)).toEqual({ tipo: 'anulada' });
    expect(situacionCobro({ estado: 'Pagada', saldoPendiente: 0, fechaVencimiento: '2026-10-01' }, hoy)).toEqual({ tipo: 'pagada' });
    expect(situacionCobro({ estado: 'Emitida', saldoPendiente: 0.004, fechaVencimiento: '2026-10-01' }, hoy)).toEqual({ tipo: 'pagada' });
    expect(situacionCobro({ estado: 'Emitida', saldoPendiente: 100, fechaVencimiento: null }, hoy)).toEqual({ tipo: 'contado' });
  });

  it('cuenta días calendario hasta el vencimiento o desde que venció', () => {
    expect(situacionCobro({ estado: 'Emitida', saldoPendiente: 1, fechaVencimiento: '2026-12-21' }, hoy)).toEqual({ tipo: 'alDia', diasParaVencer: 30 });
    expect(situacionCobro({ estado: 'Emitida', saldoPendiente: 1, fechaVencimiento: '2026-11-21' }, hoy)).toEqual({ tipo: 'venceHoy' });
    expect(situacionCobro({ estado: 'Emitida', saldoPendiente: 1, fechaVencimiento: '2026-11-20' }, hoy)).toEqual({ tipo: 'vencida', diasVencida: 1 });
    expect(situacionCobro({ estado: 'Emitida', saldoPendiente: 1, fechaVencimiento: '2026-08-01' }, hoy)).toEqual({ tipo: 'vencida', diasVencida: 112 });
  });

  it('clasifica la antigüedad en los tramos del reporte de CxC', () => {
    expect([0, 1, 30, 31, 60, 61, 90, 91].map(tramoAntiguedad)).toEqual([
      'Corriente',
      '1-30 días',
      '1-30 días',
      '31-60 días',
      '31-60 días',
      '61-90 días',
      '61-90 días',
      'Más de 90 días',
    ]);
  });
});

describe('resumenCobro', () => {
  it('cuadra total − cobros − notas de crédito contra el saldo pendiente', () => {
    expect(resumenCobro(FACTURA)).toEqual({ total: 2360, cobrado: 2360, acreditado: 0, saldoPendiente: 0, cuadra: true });

    const parcial = {
      total: 1180,
      saldoPendiente: 380.1,
      pagos: [pago(500.0), pago(199.9)],
      notasCredito: [nota(100)],
    };
    expect(resumenCobro(parcial)).toMatchObject({ cobrado: 699.9, acreditado: 100, cuadra: true });
  });

  it('detecta un descuadre', () => {
    expect(resumenCobro({ total: 1000, saldoPendiente: 900, pagos: [pago(500)], notasCredito: [] }).cuadra).toBe(false);
  });

  it('descuenta las notas de crédito del saldo', () => {
    expect(resumenCobro({ total: 1000, saldoPendiente: 0, pagos: [], notasCredito: [nota(1000)] }).cuadra).toBe(true);
  });

  it('reconoce como cobrada una factura pagada de contado sin cobros de CxC', () => {
    expect(
      resumenCobro({ total: 1000, saldoPendiente: 0, pagos: [], notasCredito: [], estado: 'Pagada', metodoPago: 'Efectivo' }),
    ).toEqual({ total: 1000, cobrado: 1000, acreditado: 0, saldoPendiente: 0, cuadra: true });
    expect(
      resumenCobro({ total: 1000, saldoPendiente: 0, pagos: [], notasCredito: [nota(100)], estado: 'Pagada', metodoPago: 'Efectivo' }),
    ).toMatchObject({ cobrado: 1000, acreditado: 100, cuadra: true });
  });
});

describe('utilidades de la factura', () => {
  it('arma un nombre de archivo seguro para el PDF', () => {
    expect(nombreArchivoPdf(FACTURA)).toBe('FAC-000042_E310000000042.pdf');
    expect(nombreArchivoPdf({ numeroFactura: 'FAC/1:2', encf: null })).toBe('FAC-1-2.pdf');
  });

  it('solo enlaza URLs https de consulta', () => {
    expect(urlSegura('https://ecf.dgii.gov.do/x')).toBe('https://ecf.dgii.gov.do/x');
    expect(urlSegura('javascript:alert(1)')).toBeNull();
    expect(urlSegura('http://inseguro')).toBeNull();
    expect(urlSegura('no es url')).toBeNull();
    expect(urlSegura(null)).toBeNull();
  });

  it('formatea moneda dominicana con RD$, miles con coma y 2 decimales', () => {
    expect(formatoMoneda(1234567.5)).toBe('RD$1,234,567.50');
    expect(formatoMoneda(0)).toBe('RD$0.00');
    expect(formatoMoneda(-10)).toBe('-RD$10.00');
    expect(formatoMoneda(null)).toBe('RD$0.00');
  });
});
