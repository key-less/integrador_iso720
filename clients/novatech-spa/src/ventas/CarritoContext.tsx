import { createContext, useCallback, useContext, useMemo, useReducer, useState, type Dispatch, type ReactNode } from 'react';
import { CARRITO_VACIO, reducirCarrito, type AccionCarrito, type EstadoCarrito } from './carrito';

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
}

const CarritoContexto = createContext<ValorCarrito | null>(null);

/**
 * Borrador de la venta en memoria (cliente, líneas, método de pago), compartido entre el catálogo,
 * el detalle de producto y la pantalla de nueva venta. Se monta con `key = usuario`, así que al cerrar
 * sesión desaparece y otro usuario no hereda el carrito.
 */
export function CarritoProvider({ children }: { children: ReactNode }) {
  const [carrito, despachar] = useReducer(reducirCarrito, CARRITO_VACIO);
  const [recientes, setRecientes] = useState<FacturaReciente[]>([]);

  const registrarFactura = useCallback((f: FacturaReciente) => {
    setRecientes((actuales) => [f, ...actuales.filter((r) => r.facturaId !== f.facturaId)].slice(0, 10));
  }, []);

  const valor = useMemo(() => ({ carrito, despachar, recientes, registrarFactura }), [carrito, recientes, registrarFactura]);
  return <CarritoContexto.Provider value={valor}>{children}</CarritoContexto.Provider>;
}

export function useCarrito(): ValorCarrito {
  const valor = useContext(CarritoContexto);
  if (!valor) throw new Error('useCarrito debe usarse dentro de <CarritoProvider>.');
  return valor;
}
