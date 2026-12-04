import type { MotivoRechazoVenta, ProblemDetails } from './tipos';

/**
 * Error HTTP de la API: la respuesta llegó, pero con un código que no es 2xx.
 * Se separa del error de red porque significan cosas distintas para el usuario: aquí el servidor
 * sí decidió (y, en una venta, sabemos con certeza que no se registró).
 */
export class ApiError extends Error {
  readonly status: number;
  readonly problema: ProblemDetails | null;
  /** Texto en lenguaje de negocio para mostrar como encabezado del aviso. */
  readonly explicacion: string;
  /** `detail` del servidor (en español), si vino. */
  readonly detalle: string | null;
  /** `codigo` del ProblemDetails (rechazos de negocio). */
  readonly codigo: string | null;
  /** Errores por campo de un ValidationProblemDetails (400). */
  readonly errores: Record<string, string[]>;

  constructor(status: number, problema: ProblemDetails | null, explicacion: string) {
    super(problema?.detail ?? problema?.title ?? explicacion);
    this.name = 'ApiError';
    this.status = status;
    this.problema = problema;
    this.explicacion = explicacion;
    this.detalle = problema?.detail ?? null;
    this.codigo = problema?.codigo ?? null;
    this.errores = problema?.errors ?? {};
  }

  /** Lista plana de los mensajes de validación, para mostrarlos debajo del aviso. */
  get mensajesValidacion(): string[] {
    return Object.values(this.errores).flat();
  }
}

/**
 * La solicitud no obtuvo respuesta (sin conexión, certificado no aceptado, CORS, tiempo agotado).
 * En una operación de escritura el resultado es **incierto**: el servidor pudo haberla procesado.
 */
export class ErrorRed extends Error {
  constructor(mensaje: string, options?: { cause?: unknown }) {
    super(mensaje, options);
    this.name = 'ErrorRed';
  }
}

/**
 * Explicación en lenguaje de negocio de cada rechazo 422 de `POST /api/ventas`.
 * El `detail` del servidor trae el caso concreto (qué producto, cuánto crédito); esto dice qué hacer.
 */
const EXPLICACION_RECHAZO: Record<MotivoRechazoVenta, string> = {
  Ninguno: 'La venta no se pudo registrar.',
  Validacion: 'Hay datos de la venta que no son válidos. Revise el carrito.',
  ClienteNoDisponible: 'El cliente seleccionado no está disponible para ventas (puede estar inactivo). Elija otro cliente.',
  ProductoNoDisponible: 'Uno de los productos ya no está disponible para la venta. Quítelo del carrito.',
  StockInsuficiente: 'No hay existencia suficiente de uno de los productos. Reduzca la cantidad o quítelo del carrito.',
  CreditoNoPermitido:
    'El cliente no puede comprar a crédito: excede su límite o tiene cuentas vencidas. Cobre de contado o reduzca el monto.',
  DescuentoNoPermitido: 'El descuento aplicado supera el máximo que permite su rol. Ajuste el porcentaje.',
  Concurrencia: 'Otro usuario modificó los mismos datos al mismo tiempo. Revise el carrito y vuelva a intentarlo.',
  SecuenciaAgotada:
    'Se agotó la secuencia de comprobantes fiscales autorizada por la DGII. Avise al administrador para cargar una nueva.',
  ErrorEmision: 'La factura no se pudo emitir. Inténtelo de nuevo en unos minutos o avise al administrador.',
  AutorizacionNoPermitida:
    'No puede autorizar esta venta: su rol no lo permite o la venta es suya. Debe autorizarla otra persona con permiso.',
};

/** Rechazos del alta de clientes y productos (`MotivoRechazoCreacion` en el servidor). */
const EXPLICACION_ALTA: Record<string, string> = {
  Duplicado: 'Ya existe un registro con esos datos. Revise el documento, el email o el SKU.',
  CategoriaNoDisponible: 'La categoría elegida ya no está disponible. Elija otra.',
  PrecioMenorQueCosto: 'El precio de venta no puede ser menor que el costo.',
};

export function explicarRechazo(codigo: string | null | undefined): string {
  if (codigo && codigo in EXPLICACION_RECHAZO) {
    return EXPLICACION_RECHAZO[codigo as MotivoRechazoVenta];
  }
  return 'La operación no cumple una regla de negocio y no se registró.';
}

/** Explicación general según el código HTTP, cuando no es un rechazo de negocio. */
export function explicarEstado(status: number, problema: ProblemDetails | null): string {
  // La API distingue por `codigo` incluso fuera del 422 (409 Concurrencia, 503 SecuenciaAgotada, 500 ErrorEmision).
  const alta = problema?.codigo ? EXPLICACION_ALTA[problema.codigo] : undefined;
  if (alta) return alta;
  const porCodigo = problema?.codigo && problema.codigo in EXPLICACION_RECHAZO && problema.codigo !== 'Ninguno';
  if (porCodigo && [403, 409, 422, 500, 503].includes(status)) return explicarRechazo(problema?.codigo);
  switch (status) {
    case 400:
      return 'Revise los datos enviados.';
    case 401:
      return 'Su sesión expiró o no es válida. Inicie sesión de nuevo.';
    case 403:
      return 'No tiene permiso para realizar esta operación.';
    case 404:
      return 'No se encontró lo que busca, o no tiene acceso a él.';
    case 409:
      return status === 409 && !porCodigo ? 'La operación entra en conflicto con el estado actual (por ejemplo, la clave de operación ya se usó). Revise y vuelva a intentarlo.' : explicarRechazo('Concurrencia');
    case 422:
      return explicarRechazo(problema?.codigo);
    case 429:
      return 'Demasiados intentos seguidos. Espere un minuto antes de volver a intentarlo.';
    default:
      return status >= 500
        ? 'El servidor tuvo un problema al procesar la solicitud. Inténtelo de nuevo en unos minutos.'
        : 'La solicitud no se pudo completar.';
  }
}

/** Texto para mostrar de cualquier error capturado. */
export function mensajeDeError(error: unknown): string {
  if (error instanceof ApiError) return error.detalle ?? error.explicacion;
  if (error instanceof ErrorRed) return error.message;
  if (error instanceof Error) return error.message;
  return 'Ocurrió un error inesperado.';
}
