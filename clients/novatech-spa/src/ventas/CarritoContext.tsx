import { createContext, useCallback, useContext, useMemo, useReducer, useRef, useState, type Dispatch, type ReactNode } from 'react';
import { CARRITO_VACIO, reducirCarrito, type AccionCarrito, type EstadoCarrito } from './carrito';
import { IntentoVenta } from './intentoVenta';

export interface FacturaReciente {
  facturaId: number;
  numeroFactura: string;
  encf: string | null;
  total: number;
  emitidaEn: string;
}

interface ValorCarrito {
  carrito: EstadoCarrito;
  despachar: Dispatch<AccionCarrito>;
  /** Facturas emitidas en esta sesión, para volver a ellas (la API no tiene listado de facturas). */
  recientes: FacturaReciente[];
  registrarFactura(f: FacturaReciente): void;
  /**
   * Intento de venta en curso. Vive aquí y no en la pantalla: si el resultado quedó incierto y el usuario
   * navega a otra pantalla, al volver el reintento debe usar la MISMA `claveOperacion`.
   */
  intento: IntentoVenta;
  /** Error del último envío incierto (null si no hay uno pendiente). Mientras exista, el carrito no se edita. */
  incierto: { error: unknown } | null;
  marcarIncierto(estado: { error: unknown } | null): void;
}

const CarritoContexto = createContext<ValorCarrito | null>(null);

/**
 * Borrador de la venta en memoria (cliente, líneas, método de pago), compartido entre el catálogo,
 * el detalle de producto y la pantalla de nueva venta. Se monta con `key = usuario`, así que al cerrar
 * sesión desaparece y otro usuario no hereda el carrito.
 */
export function CarritoProvider({ children }: { children: ReactNode }) {
  const [carrito, despacharSinFiltro] = useReducer(reducirCarrito, CARRITO_VACIO);
  const intento = useRef(new IntentoVenta()).current;
  const [incierto, marcarIncierto] = useState<{ error: unknown } | null>(null);
  // Con un envío incierto el carrito queda congelado: el reintento tiene que ser exactamente la misma operación.
  const despachar = useCallback<Dispatch<AccionCarrito>>(
    (accion) => {
      if (intento.incierto) return;
      despacharSinFiltro(accion);
    },
    [intento],
  );
  const [recientes, setRecientes] = useState<FacturaReciente[]>([]);

  const registrarFactura = useCallback((f: FacturaReciente) => {
    setRecientes((actuales) => [f, ...actuales.filter((r) => r.facturaId !== f.facturaId)].slice(0, 10));
  }, []);

  const valor = useMemo(
    () => ({ carrito, despachar, recientes, registrarFactura, intento, incierto, marcarIncierto }),
    [carrito, despachar, recientes, registrarFactura, intento, incierto],
  );
  return <CarritoContexto.Provider value={valor}>{children}</CarritoContexto.Provider>;
}

export function useCarrito(): ValorCarrito {
  const valor = useContext(CarritoContexto);
  if (!valor) throw new Error('useCarrito debe usarse dentro de <CarritoProvider>.');
  return valor;
}
