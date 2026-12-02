/**
 * Login único con la Web de NovaTech (código de autorización + PKCE, RFC 7636).
 *
 * 1. `prepararInicioSesion` genera `state` y el verificador PKCE, los guarda en sessionStorage (solo hasta volver)
 *    y devuelve la URL de `/Account/AutorizarSpa` con el desafío S256.
 * 2. La Web (sesión por cookie, o su login si no la hay) vuelve a `/sso#codigo=…&state=…`.
 * 3. `tomarPendiente` comprueba el `state` y entrega el verificador para canjear el código en la API.
 *
 * El token nunca pasa por la URL ni por el almacenamiento: solo el código, de un uso y 60 segundos de vida.
 */

const CLAVE = 'novatech.inicioSesion';

export interface InicioPendiente {
  state: string;
  verificador: string;
  destino: string;
}

function base64Url(bytes: Uint8Array): string {
  return btoa(String.fromCharCode(...bytes))
    .replace(/\+/g, '-')
    .replace(/\//g, '_')
    .replace(/=+$/, '');
}

function aleatorio(): string {
  return base64Url(crypto.getRandomValues(new Uint8Array(32)));
}

export async function desafioDe(verificador: string): Promise<string> {
  const huella = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(verificador));
  return base64Url(new Uint8Array(huella));
}

/** Solo rutas internas de la SPA: evita que un destino manipulado saque a la persona de la aplicación. */
export function destinoSeguro(destino: string | undefined): string {
  return destino && destino.startsWith('/') && !destino.startsWith('//') ? destino : '/catalogo';
}

export async function prepararInicioSesion(urlSistema: string, destino: string, almacen: Storage = sessionStorage): Promise<string> {
  const pendiente: InicioPendiente = {
    state: aleatorio(),
    verificador: aleatorio(),
    destino: destinoSeguro(destino),
  };
  almacen.setItem(CLAVE, JSON.stringify(pendiente));

  const url = new URL('Account/AutorizarSpa', urlSistema);
  url.searchParams.set('state', pendiente.state);
  url.searchParams.set('desafio', await desafioDe(pendiente.verificador));
  return url.href;
}

/** Lee y borra el inicio pendiente; solo lo entrega si el `state` coincide con el que generó esta pestaña. */
export function tomarPendiente(state: string, almacen: Storage = sessionStorage): InicioPendiente | null {
  const texto = almacen.getItem(CLAVE);
  almacen.removeItem(CLAVE);
  if (!texto) return null;
  try {
    const pendiente = JSON.parse(texto) as InicioPendiente;
    return pendiente.state === state && typeof pendiente.verificador === 'string' ? pendiente : null;
  } catch {
    return null;
  }
}

export function leerFragmento(hash: string): { codigo: string; state: string } | null {
  const parametros = new URLSearchParams(hash.replace(/^#/, ''));
  const codigo = parametros.get('codigo');
  const state = parametros.get('state');
  return codigo && state ? { codigo, state } : null;
}
