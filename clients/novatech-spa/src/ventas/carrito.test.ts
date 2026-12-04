import { describe, expect, it } from 'vitest';
import type { ProductoApi } from '../api/tipos';
import { CLIENTE, PRODUCTO } from '../test/apiFalsa';
import {
  CARRITO_VACIO,
  avisosCredito,
  avisosLineas,
  calcularLinea,
  calcularTotales,
  lineasSolicitud,
  reducirCarrito,
  type EstadoCarrito,
  type LineaCarrito,
} from './carrito';

const linea = (parcial: Partial<LineaCarrito>): LineaCarrito => ({
  productoId: 1,
  sku: 'X',
  nombre: 'Producto',
  precio: 0,
  disponible: true,
  cantidad: 1,
  descuentoPorcentaje: 0,
  ...parcial,
});

const producto = (parcial: Partial<ProductoApi>): ProductoApi => ({ ...PRODUCTO, ...parcial });

describe('reducirCarrito', () => {
  it('agrega un producto nuevo con cantidad 1 y sin descuento', () => {
    const e = reducirCarrito(CARRITO_VACIO, { tipo: 'agregar', producto: PRODUCTO });
    expect(e.lineas).toEqual([
      { productoId: 1, sku: 'LAP-001', nombre: 'Laptop Pro 14', precio: 1000, disponible: true, cantidad: 1, descuentoPorcentaje: 0 },
    ]);
  });

  it('agregar el mismo producto suma a la línea existente (el servidor no admite productos repetidos)', () => {
    let e = reducirCarrito(CARRITO_VACIO, { tipo: 'agregar', producto: PRODUCTO });
    e = reducirCarrito(e, { tipo: 'agregar', producto: PRODUCTO, cantidad: 2 });
    expect(e.lineas).toHaveLength(1);
    expect(e.lineas[0]!.cantidad).toBe(3);
  });

  it('no conoce la existencia: solo acota la cantidad al límite del servidor; quien autoriza valida el inventario', () => {
    let e = reducirCarrito(CARRITO_VACIO, { tipo: 'agregar', producto: PRODUCTO, cantidad: 4 });
    e = reducirCarrito(e, { tipo: 'agregar', producto: PRODUCTO, cantidad: 4 });
    expect(e.lineas[0]!.cantidad).toBe(8);
    e = reducirCarrito(e, { tipo: 'cantidad', productoId: 1, cantidad: 99_999 });
    expect(e.lineas[0]!.cantidad).toBe(9999);
  });

  it('al volver a agregar un producto actualiza su disponibilidad y su precio', () => {
    let e = reducirCarrito(CARRITO_VACIO, { tipo: 'agregar', producto: PRODUCTO });
    e = reducirCarrito(e, { tipo: 'agregar', producto: producto({ disponible: false, precio: 1100 }) });
    expect(e.lineas[0]).toMatchObject({ disponible: false, precio: 1100, cantidad: 2 });
  });

  it('acota cantidad y descuento a rangos válidos', () => {
    let e = reducirCarrito(CARRITO_VACIO, { tipo: 'agregar', producto: PRODUCTO });
    e = reducirCarrito(e, { tipo: 'cantidad', productoId: 1, cantidad: 0 });
    expect(e.lineas[0]!.cantidad).toBe(1);
    e = reducirCarrito(e, { tipo: 'cantidad', productoId: 1, cantidad: Number.NaN });
    expect(e.lineas[0]!.cantidad).toBe(1);
    e = reducirCarrito(e, { tipo: 'cantidad', productoId: 1, cantidad: 2.7 });
    expect(e.lineas[0]!.cantidad).toBe(2);
    e = reducirCarrito(e, { tipo: 'descuento', productoId: 1, porcentaje: 150 });
    expect(e.lineas[0]!.descuentoPorcentaje).toBe(100);
    e = reducirCarrito(e, { tipo: 'descuento', productoId: 1, porcentaje: -5 });
    expect(e.lineas[0]!.descuentoPorcentaje).toBe(0);
  });

  it('acota los días de crédito entre 1 y 120, como el servidor', () => {
    expect(reducirCarrito(CARRITO_VACIO, { tipo: 'diasCredito', dias: 500 }).diasCredito).toBe(120);
    expect(reducirCarrito(CARRITO_VACIO, { tipo: 'diasCredito', dias: 0 }).diasCredito).toBe(1);
  });

  it('quitar elimina la línea y vaciar deja el carrito inicial', () => {
    let e: EstadoCarrito = reducirCarrito(CARRITO_VACIO, { tipo: 'agregar', producto: PRODUCTO });
    e = reducirCarrito(e, { tipo: 'agregar', producto: producto({ id: 2, sku: 'B' }) });
    e = reducirCarrito(e, { tipo: 'cliente', cliente: CLIENTE });
    e = reducirCarrito(e, { tipo: 'quitar', productoId: 1 });
    expect(e.lineas.map((l) => l.productoId)).toEqual([2]);
    expect(reducirCarrito(e, { tipo: 'vaciar' })).toEqual(CARRITO_VACIO);
  });

  it('lineasSolicitud produce exactamente el formato de POST /api/ventas', () => {
    expect(lineasSolicitud([linea({ productoId: 9, cantidad: 2, descuentoPorcentaje: 5, precio: 10 })])).toEqual([
      { productoId: 9, cantidad: 2, descuentoPorcentaje: 5 },
    ]);
  });
});

describe('totales (réplica de CalculoVenta del servidor)', () => {
  it('aplica el descuento antes del ITBIS y redondea cada paso a 2 decimales', () => {
    // 3 × 33.33 = 99.99; descuento 10 % = 9.999 → 10.00; subtotal 89.99; ITBIS 18 % = 16.1982 → 16.20.
    const t = calcularTotales([linea({ precio: 33.33, cantidad: 3, descuentoPorcentaje: 10 })], 0.18);
    expect(t).toEqual({ bruto: 99.99, descuento: 10, subTotal: 89.99, itbis: 16.2, total: 106.19, cantidadArticulos: 3 });
  });

  it('redondea los medios alejándose de cero (MidpointRounding.AwayFromZero), no al par', () => {
    // 0.25 × 50 % = 0.125 → 0.13 (el redondeo bancario daría 0.12).
    expect(calcularLinea(linea({ precio: 0.25, descuentoPorcentaje: 50 }), 0.18).descuento).toBe(0.13);
  });

  it('calcula el ITBIS sobre el subtotal de la venta, no sumando el ITBIS de cada línea', () => {
    // Cada línea: 0.25 × 18 % = 0.045 → 0.05 (sumadas darían 0.10). Sobre el total: 0.50 × 18 % = 0.09.
    const lineas = [linea({ productoId: 1, precio: 0.25 }), linea({ productoId: 2, precio: 0.25 })];
    expect(lineas.map((l) => calcularLinea(l, 0.18).itbis)).toEqual([0.05, 0.05]);
    const t = calcularTotales(lineas, 0.18);
    expect(t.itbis).toBe(0.09);
    expect(t.total).toBe(0.59);
  });

  it('no arrastra errores de coma flotante', () => {
    const t = calcularTotales([linea({ productoId: 1, precio: 0.1 }), linea({ productoId: 2, precio: 0.2 })], 0.18);
    expect(t.subTotal).toBe(0.3);
    expect(t.itbis).toBe(0.05);
    expect(t.total).toBe(0.35);
  });

  it('carrito vacío da cero', () => {
    expect(calcularTotales([], 0.18)).toEqual({ bruto: 0, descuento: 0, subTotal: 0, itbis: 0, total: 0, cantidadArticulos: 0 });
  });

  it('una venta típica: 2 laptops a RD$1,000 con 5 % de descuento', () => {
    const t = calcularTotales([linea({ precio: 1000, cantidad: 2, descuentoPorcentaje: 5 })], 0.18);
    expect(t).toMatchObject({ bruto: 2000, descuento: 100, subTotal: 1900, itbis: 342, total: 2242 });
  });
});

describe('avisos previos al envío', () => {
  it('avisa si una venta a crédito supera el crédito disponible o el cliente tiene vencidas', () => {
    expect(avisosCredito(CLIENTE, 'Credito', 40000)).toEqual([]);
    expect(avisosCredito(CLIENTE, 'Credito', 40000.01)).toHaveLength(1);
    expect(avisosCredito({ ...CLIENTE, tieneCuentasVencidas: true }, 'Credito', 1)[0]).toMatch(/vencidas/);
    // De contado no aplica el límite de crédito.
    expect(avisosCredito({ ...CLIENTE, tieneCuentasVencidas: true }, 'Efectivo', 999999)).toEqual([]);
  });

  it('avisa de existencia y de descuentos por encima del máximo del rol', () => {
    const avisos = avisosLineas(
      [linea({ nombre: 'A', disponible: false }), linea({ productoId: 2, nombre: 'B', descuentoPorcentaje: 15 })],
      10,
    );
    expect(avisos).toEqual(['A: sin existencia según el catálogo.', 'B: el descuento (15 %) supera el máximo de su rol (10 %).']);
  });
});
