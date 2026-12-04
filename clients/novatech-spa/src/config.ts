/**
 * El cliente integrado usa el mismo origen que la Web. Para un servidor independiente,
 * VITE_API_URL se fija al compilar y por defecto apunta al perfil https de NovaTech.Web.
 */
export const API_URL: string =
  import.meta.env.MODE === 'integrado' ? window.location.origin : import.meta.env.VITE_API_URL?.trim() || 'https://localhost:7180';

/** La web MVC (sistema completo) se sirve desde el mismo servidor que la API. */
export const URL_SISTEMA_COMPLETO: string = new URL('/', API_URL).href;

/**
 * Tasa de ITBIS que se usa SOLO para mostrar un total de referencia en el carrito.
 * El total oficial lo calcula el servidor con su configuración (`Facturacion:TasaItbis`).
 */
export const TASA_ITBIS_REFERENCIA = 0.18;

/** Mismo límite que `VentaCreateViewModel.MaximoDiasCredito` en el servidor. */
export const MAXIMO_DIAS_CREDITO = 120;

/** Mismo límite que `VentaCreateViewModel.MaximoLineas`. */
export const MAXIMO_LINEAS = 50;

/** Mismo rango que `VentaLineaViewModel.Cantidad`. */
export const MAXIMA_CANTIDAD = 9999;

/**
 * Descuento máximo por rol, copiado de `PoliticaVentas.DescuentoMaximoPorcentaje` solo como ayuda visual.
 * El servidor es quien decide (responde 422 `DescuentoNoPermitido` si se excede).
 */
export function descuentoMaximoPorRol(rol: string | undefined): number {
  switch (rol) {
    case 'Administrador':
      return 30;
    case 'Supervisor':
      return 20;
    case 'Vendedor':
      return 10;
    default:
      return 0;
  }
}
