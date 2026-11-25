import type { ClienteApi, LineaVentaSolicitud, MetodoPago, ProductoApi } from '../api/tipos';
import { MAXIMA_CANTIDAD, MAXIMO_DIAS_CREDITO } from '../config';

/**
 * Carrito de la nueva venta: lógica pura (sin React) para poder probarla sola.
 *
 * Los totales replican el cálculo del servidor (`CalculoVenta`) en centavos enteros para no arrastrar
 * errores de coma flotante:
 *   bruto      = redondear(cantidad × precio)
 *   descuento  = redondear(bruto × % / 100)           (el descuento va ANTES del impuesto)
 *   subtotal   = bruto − descuento                      (por línea)
 *   ITBIS      = redondear(Σ subtotales × tasa)         (sobre el total, no sumando líneas)
 *   total      = Σ subtotales + ITBIS
 * con redondeo a 2 decimales "alejándose de cero" (MidpointRounding.AwayFromZero).
 * Aun así es solo una referencia: el total oficial lo calcula el servidor con el precio vigente.
 */

export interface LineaCarrito {
  productoId: number;
  sku: string;
  nombre: string;
  precio: number;
  /** Existencia que informó la API al agregarlo; sirve para avisar, el servidor vuelve a validar. */
  stock: number;
  cantidad: number;
  descuentoPorcentaje: number;
}

export interface EstadoCarrito {
  lineas: LineaCarrito[];
  cliente: ClienteApi | null;
  metodoPago: MetodoPago;
  diasCredito: number;
}

export const CARRITO_VACIO: EstadoCarrito = {
  lineas: [],
  cliente: null,
  metodoPago: 'Efectivo',
  diasCredito: 30,
};

export type AccionCarrito =
  | { tipo: 'agregar'; producto: ProductoApi; cantidad?: number }
  | { tipo: 'cantidad'; productoId: number; cantidad: number }
  | { tipo: 'descuento'; productoId: number; porcentaje: number }
  | { tipo: 'quitar'; productoId: number }
  | { tipo: 'cliente'; cliente: ClienteApi | null }
  | { tipo: 'metodoPago'; metodo: MetodoPago }
  | { tipo: 'diasCredito'; dias: number }
  | { tipo: 'vaciar' };

function acotar(valor: number, minimo: number, maximo: number): number {
  if (!Number.isFinite(valor)) return minimo;
  return Math.min(Math.max(valor, minimo), maximo);
}

/** Máximo que se deja pedir de un producto: su existencia conocida, sin pasar del límite del servidor. */
export function cantidadMaxima(linea: Pick<LineaCarrito, 'stock'>): number {
  return Math.max(1, Math.min(linea.stock, MAXIMA_CANTIDAD));
}

export function reducirCarrito(estado: EstadoCarrito, accion: AccionCarrito): EstadoCarrito {
  switch (accion.tipo) {
    case 'agregar': {
      const { producto } = accion;
      const sumar = Math.trunc(accion.cantidad ?? 1);
      if (sumar < 1) return estado;
      const existente = estado.lineas.find((l) => l.productoId === producto.id);
      if (existente) {
        // El servidor no acepta el mismo producto dos veces en una venta: se suma a la línea existente.
        return {
          ...estado,
          lineas: estado.lineas.map((l) =>
            l.productoId === producto.id
              ? { ...l, stock: producto.stock, precio: producto.precio, cantidad: acotar(l.cantidad + sumar, 1, cantidadMaxima({ stock: producto.stock })) }
              : l,
          ),
        };
      }
      const nueva: LineaCarrito = {
        productoId: producto.id,
        sku: producto.sku,
        nombre: producto.nombre,
        precio: producto.precio,
        stock: producto.stock,
        cantidad: acotar(sumar, 1, cantidadMaxima(producto)),
        descuentoPorcentaje: 0,
      };
      return { ...estado, lineas: [...estado.lineas, nueva] };
    }
    case 'cantidad':
      return {
        ...estado,
        lineas: estado.lineas.map((l) =>
          l.productoId === accion.productoId ? { ...l, cantidad: acotar(Math.trunc(accion.cantidad), 1, cantidadMaxima(l)) } : l,
        ),
      };
    case 'descuento':
      return {
        ...estado,
        lineas: estado.lineas.map((l) =>
          l.productoId === accion.productoId
            ? { ...l, descuentoPorcentaje: Math.round(acotar(accion.porcentaje, 0, 100) * 100) / 100 }
            : l,
        ),
      };
    case 'quitar':
      return { ...estado, lineas: estado.lineas.filter((l) => l.productoId !== accion.productoId) };
    case 'cliente':
      return { ...estado, cliente: accion.cliente };
    case 'metodoPago':
      return { ...estado, metodoPago: accion.metodo };
    case 'diasCredito':
      return { ...estado, diasCredito: acotar(Math.trunc(accion.dias), 1, MAXIMO_DIAS_CREDITO) };
    case 'vaciar':
      return CARRITO_VACIO;
  }
}

// ── Cálculo de totales (en centavos) ───────────────────────────────────────

/** División entera redondeada a la mitad alejándose de cero, exacta para enteros. */
function dividirRedondeando(numerador: number, divisor: number): number {
  const signo = numerador < 0 ? -1 : 1;
  const n = Math.abs(numerador);
  const cociente = Math.floor(n / divisor);
  const resto = n - cociente * divisor;
  return signo * (resto * 2 >= divisor ? cociente + 1 : cociente);
}

const aCentavos = (monto: number) => Math.round(monto * 100);
/** Porcentaje o tasa en centésimas de punto (18 % → 1800), para operar solo con enteros. */
const aPuntosBase = (porcentaje: number) => Math.round(porcentaje * 100);

export interface TotalesLinea {
  bruto: number;
  descuento: number;
  subTotal: number;
  /** Informativo, igual que en la representación impresa: el ITBIS oficial se calcula sobre el total. */
  itbis: number;
}

export interface TotalesCarrito {
  bruto: number;
  descuento: number;
  subTotal: number;
  itbis: number;
  total: number;
  cantidadArticulos: number;
}

export function calcularLinea(linea: Pick<LineaCarrito, 'cantidad' | 'precio' | 'descuentoPorcentaje'>, tasaItbis: number): TotalesLinea {
  const brutoC = linea.cantidad * aCentavos(linea.precio);
  const descuentoC = dividirRedondeando(brutoC * aPuntosBase(linea.descuentoPorcentaje), 10_000);
  const subC = brutoC - descuentoC;
  const itbisC = dividirRedondeando(subC * aPuntosBase(tasaItbis * 100), 10_000);
  return { bruto: brutoC / 100, descuento: descuentoC / 100, subTotal: subC / 100, itbis: itbisC / 100 };
}

export function calcularTotales(lineas: LineaCarrito[], tasaItbis: number): TotalesCarrito {
  let brutoC = 0;
  let descuentoC = 0;
  let cantidad = 0;
  for (const l of lineas) {
    const t = calcularLinea(l, tasaItbis);
    brutoC += aCentavos(t.bruto);
    descuentoC += aCentavos(t.descuento);
    cantidad += l.cantidad;
  }
  const subC = brutoC - descuentoC;
  const itbisC = dividirRedondeando(subC * aPuntosBase(tasaItbis * 100), 10_000);
  return {
    bruto: brutoC / 100,
    descuento: descuentoC / 100,
    subTotal: subC / 100,
    itbis: itbisC / 100,
    total: (subC + itbisC) / 100,
    cantidadArticulos: cantidad,
  };
}

/** Líneas en el formato de `POST /api/ventas`. */
export function lineasSolicitud(lineas: LineaCarrito[]): LineaVentaSolicitud[] {
  return lineas.map((l) => ({ productoId: l.productoId, cantidad: l.cantidad, descuentoPorcentaje: l.descuentoPorcentaje }));
}

// ── Avisos previos al envío (el servidor tiene la última palabra) ──────────

export function avisosCredito(cliente: ClienteApi | null, metodo: MetodoPago, total: number): string[] {
  if (!cliente || metodo !== 'Credito') return [];
  const avisos: string[] = [];
  if (cliente.tieneCuentasVencidas) {
    avisos.push('El cliente tiene cuentas vencidas: el servidor rechazará la venta a crédito hasta que se pongan al día.');
  }
  if (total > cliente.creditoDisponible) {
    avisos.push('El total estimado supera el crédito disponible del cliente.');
  }
  return avisos;
}

export function avisosLineas(lineas: LineaCarrito[], descuentoMaximo: number): string[] {
  const avisos: string[] = [];
  for (const l of lineas) {
    if (l.stock <= 0) avisos.push(`${l.nombre}: sin existencia según el catálogo.`);
    else if (l.cantidad > l.stock) avisos.push(`${l.nombre}: la cantidad supera la existencia (${l.stock}).`);
    if (l.descuentoPorcentaje > descuentoMaximo) {
      avisos.push(`${l.nombre}: el descuento (${l.descuentoPorcentaje} %) supera el máximo de su rol (${descuentoMaximo} %).`);
    }
  }
  return avisos;
}
