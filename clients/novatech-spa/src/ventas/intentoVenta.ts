/**
 * Clave de idempotencia de la venta (`claveOperacion`).
 *
 * Problema que resuelve: si la red falla después de enviar `POST /api/ventas`, el cliente no sabe si la
 * venta se registró. Reintentar con una clave nueva podría facturar dos veces; reintentar con la MISMA
 * clave es seguro, porque el servidor reconoce la operación y devuelve la venta original (200, `esReintento`).
 *
 * Reglas:
 * - La clave se genera una sola vez por intento de venta (al primer envío) con `crypto.randomUUID()`.
 * - Un error de red o un 5xx deja el resultado **incierto**: la clave se conserva y la pantalla bloquea la
 *   edición del carrito, para que el reintento sea exactamente la misma operación.
 * - Un rechazo definitivo (4xx) significa que el servidor no registró nada: el usuario corrige el carrito y el
 *   reenvío es un intento NUEVO, con otra clave. Reusar la clave con un contenido distinto sería ambiguo para el
 *   servidor (los sistemas de pago, como Stripe, lo rechazan), y no hace falta: no hay venta que proteger.
 *   Es seguro incluso si el 4xx llegó en un reintento: si el primer envío se hubiera registrado, el servidor
 *   habría respondido 200 con la venta original, no un rechazo.
 * - Un éxito (o descartar explícitamente) también libera la clave: la siguiente venta tendrá otra.
 */

export type ResultadoEnvio = 'exito' | 'rechazo' | 'incierto';

export function generarClaveOperacion(): string {
  const c = globalThis.crypto;
  if (c && typeof c.randomUUID === 'function') return c.randomUUID();
  // Respaldo para contextos sin randomUUID (navegadores antiguos): UUID v4 con getRandomValues.
  const bytes = new Uint8Array(16);
  c.getRandomValues(bytes);
  bytes[6] = (bytes[6]! & 0x0f) | 0x40;
  bytes[8] = (bytes[8]! & 0x3f) | 0x80;
  const hex = Array.from(bytes, (b) => b.toString(16).padStart(2, '0')).join('');
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`;
}

export class IntentoVenta {
  private clave: string | null = null;
  private resultadoIncierto = false;

  constructor(private readonly generar: () => string = generarClaveOperacion) {}

  /** Clave para este envío: la misma hasta que haya un éxito o se descarte el intento. */
  claveParaEnvio(): string {
    this.clave ??= this.generar();
    return this.clave;
  }

  get claveActual(): string | null {
    return this.clave;
  }

  /** Verdadero si el último envío quedó sin respuesta y hay que reintentar con la misma clave. */
  get incierto(): boolean {
    return this.resultadoIncierto;
  }

  registrar(resultado: ResultadoEnvio): void {
    switch (resultado) {
      case 'exito':
      case 'rechazo':
        this.clave = null;
        this.resultadoIncierto = false;
        break;
      case 'incierto':
        this.resultadoIncierto = true;
        break;
    }
  }

  /** El usuario decide abandonar el intento incierto y empezar otra venta (con otra clave). */
  descartar(): void {
    this.clave = null;
    this.resultadoIncierto = false;
  }
}
