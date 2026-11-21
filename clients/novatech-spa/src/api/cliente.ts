import { ApiError, ErrorRed, explicarEstado } from './errores';
import type { ProblemDetails } from './tipos';

export type ValorConsulta = string | number | boolean | null | undefined;

export interface OpcionesCliente {
  /** URL base de la API, p. ej. `https://localhost:7180`. */
  baseUrl: string;
  /** Devuelve el token vigente; se lee en cada solicitud para no capturar uno viejo. */
  obtenerToken: () => string | null;
  /** Se llama cuando la API responde 401 a una solicitud autenticada: la sesión ya no sirve. */
  alNoAutorizado?: () => void;
  /** Inyectable para las pruebas. Por defecto, el `fetch` global. */
  fetch?: typeof fetch;
  /** Tiempo máximo de espera por solicitud, en milisegundos. */
  tiempoEsperaMs?: number;
}

export interface OpcionesSolicitud {
  metodo?: 'GET' | 'POST';
  consulta?: Record<string, ValorConsulta>;
  cuerpo?: unknown;
  /** `json` (por defecto) o `blob` para descargas como el PDF. */
  formato?: 'json' | 'blob';
  /** Solicitudes anónimas (login): no envía Bearer y un 401 no cierra la sesión. */
  anonima?: boolean;
  signal?: AbortSignal;
}

export interface RespuestaApi<T> {
  status: number;
  datos: T;
  encabezados: Headers;
}

export interface ClienteHttp {
  solicitar<T>(ruta: string, opciones?: OpcionesSolicitud): Promise<RespuestaApi<T>>;
  get<T>(ruta: string, consulta?: Record<string, ValorConsulta>, signal?: AbortSignal): Promise<T>;
  post<T>(ruta: string, cuerpo: unknown): Promise<RespuestaApi<T>>;
  descargar(ruta: string): Promise<Blob>;
}

/** Arma la URL completa omitiendo los parámetros vacíos, para no mandar `?q=&categoriaId=`. */
export function construirUrl(baseUrl: string, ruta: string, consulta?: Record<string, ValorConsulta>): string {
  const base = baseUrl.replace(/\/+$/, '');
  const camino = ruta.startsWith('/') ? ruta : `/${ruta}`;
  const parametros = new URLSearchParams();
  for (const [clave, valor] of Object.entries(consulta ?? {})) {
    if (valor === undefined || valor === null || valor === '') continue;
    parametros.append(clave, String(valor));
  }
  const texto = parametros.toString();
  return texto ? `${base}${camino}?${texto}` : `${base}${camino}`;
}

async function leerProblema(respuesta: Response): Promise<ProblemDetails | null> {
  const tipo = respuesta.headers.get('content-type') ?? '';
  try {
    if (tipo.includes('json')) {
      return (await respuesta.json()) as ProblemDetails;
    }
    const texto = await respuesta.text();
    return texto ? { title: texto.slice(0, 300) } : null;
  } catch {
    return null;
  }
}

/**
 * Cliente HTTP de la API. Concentra en un solo lugar:
 * - el encabezado `Authorization: Bearer` (el token vive en memoria, nunca en localStorage);
 * - la lectura de `application/problem+json` y su traducción a `ApiError` con un mensaje de negocio;
 * - el cierre de sesión ante un 401 (token expirado, alterado o usuario desactivado);
 * - la distinción entre "el servidor dijo que no" (`ApiError`) y "no hubo respuesta" (`ErrorRed`).
 */
export function crearClienteApi(opciones: OpcionesCliente): ClienteHttp {
  const hacerFetch = opciones.fetch ?? ((...args: Parameters<typeof fetch>) => globalThis.fetch(...args));
  const tiempoEspera = opciones.tiempoEsperaMs ?? 30_000;

  async function solicitar<T>(ruta: string, op: OpcionesSolicitud = {}): Promise<RespuestaApi<T>> {
    const encabezados = new Headers({ Accept: op.formato === 'blob' ? 'application/pdf, application/problem+json' : 'application/json' });
    const token = op.anonima ? null : opciones.obtenerToken();
    if (token) encabezados.set('Authorization', `Bearer ${token}`);
    if (op.cuerpo !== undefined) encabezados.set('Content-Type', 'application/json');

    // Tiempo de espera propio: sin él, una API colgada deja el botón "Procesando" para siempre.
    const control = new AbortController();
    const temporizador = setTimeout(() => control.abort(), tiempoEspera);
    op.signal?.addEventListener('abort', () => control.abort(), { once: true });

    let respuesta: Response;
    try {
      respuesta = await hacerFetch(construirUrl(opciones.baseUrl, ruta, op.consulta), {
        method: op.metodo ?? 'GET',
        headers: encabezados,
        body: op.cuerpo !== undefined ? JSON.stringify(op.cuerpo) : undefined,
        signal: control.signal,
        // La API solo acepta Bearer; no se mandan cookies (así el MVC y la SPA no se mezclan).
        credentials: 'omit',
      });
    } catch (causa) {
      if (op.signal?.aborted) throw causa;
      const mensaje = control.signal.aborted
        ? 'La API no respondió a tiempo.'
        : 'No se pudo conectar con la API. Verifique su conexión y que el certificado HTTPS de la API esté aceptado.';
      throw new ErrorRed(mensaje, { cause: causa });
    } finally {
      clearTimeout(temporizador);
    }

    if (!respuesta.ok) {
      const problema = await leerProblema(respuesta);
      if (respuesta.status === 401 && !op.anonima) {
        opciones.alNoAutorizado?.();
      }
      throw new ApiError(respuesta.status, problema, explicarEstado(respuesta.status, problema));
    }

    let datos: unknown = undefined;
    if (op.formato === 'blob') {
      datos = await respuesta.blob();
    } else if (respuesta.status !== 204) {
      const texto = await respuesta.text();
      datos = texto ? JSON.parse(texto) : undefined;
    }
    return { status: respuesta.status, datos: datos as T, encabezados: respuesta.headers };
  }

  return {
    solicitar,
    get: async <T>(ruta: string, consulta?: Record<string, ValorConsulta>, signal?: AbortSignal) =>
      (await solicitar<T>(ruta, { consulta, signal })).datos,
    post: <T>(ruta: string, cuerpo: unknown) => solicitar<T>(ruta, { metodo: 'POST', cuerpo }),
    descargar: async (ruta: string) => (await solicitar<Blob>(ruta, { formato: 'blob' })).datos,
  };
}
