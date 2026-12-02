import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { crearClienteApi, type ClienteHttp } from '../api/cliente';
import { solicitarToken } from '../api/endpoints';
import type { UsuarioApi } from '../api/tipos';
import { API_URL } from '../config';

interface Sesion {
  token: string;
  usuario: UsuarioApi;
  /** Momento (ms desde epoch) en que el token deja de servir. */
  expiraEn: number;
}

export interface ValorAuth {
  usuario: UsuarioApi | null;
  autenticado: boolean;
  /** Cliente HTTP que ya adjunta el token vigente y cierra la sesión ante un 401. */
  http: ClienteHttp;
  iniciarSesion(email: string, password: string): Promise<void>;
  cerrarSesion(aviso?: string): void;
  tienePermiso(...permisos: string[]): boolean;
  /** Mensaje para la pantalla de login (p. ej. "su sesión expiró"). */
  aviso: string | null;
  expiraEn: number | null;
}

const AuthContexto = createContext<ValorAuth | null>(null);

export const AVISO_SESION_EXPIRADA = 'Su sesión expiró o fue revocada. Inicie sesión de nuevo.';

interface Props {
  children: ReactNode;
  /** Inyectables para las pruebas. */
  fetch?: typeof fetch;
  apiUrl?: string;
}

/**
 * Sesión en memoria. El token NO se guarda en localStorage ni sessionStorage: un script inyectado (XSS)
 * podría leerlo de ahí. El costo es que recargar la página pide iniciar sesión de nuevo, aceptable para
 * un token que vive 30 minutos.
 */
export function AuthProvider({ children, fetch: fetchImpl, apiUrl }: Props) {
  const [sesion, setSesion] = useState<Sesion | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  // El cliente HTTP se crea una vez y lee el token de esta ref en cada solicitud.
  const tokenRef = useRef<string | null>(null);

  const cerrarSesion = useCallback((mensaje?: string) => {
    tokenRef.current = null;
    setSesion(null);
    setAviso(mensaje ?? null);
  }, []);

  const http = useMemo(
    () =>
      crearClienteApi({
        baseUrl: apiUrl ?? API_URL,
        obtenerToken: () => tokenRef.current,
        alNoAutorizado: () => {
          if (tokenRef.current) cerrarSesion(AVISO_SESION_EXPIRADA);
        },
        fetch: fetchImpl,
      }),
    [apiUrl, fetchImpl, cerrarSesion],
  );

  const iniciarSesion = useCallback(
    async (email: string, password: string) => {
      const r = await solicitarToken(http, email, password);
      tokenRef.current = r.accessToken;
      setAviso(null);
      setSesion({ token: r.accessToken, usuario: r.usuario, expiraEn: Date.now() + r.expiraEn * 1000 });
    },
    [http],
  );

  // Cierre automático al vencer el token: evita que el usuario arme una venta que fallará con 401.
  useEffect(() => {
    if (!sesion) return;
    const restante = sesion.expiraEn - Date.now();
    const temporizador = setTimeout(() => cerrarSesion(AVISO_SESION_EXPIRADA), Math.max(restante, 0));
    return () => clearTimeout(temporizador);
  }, [sesion, cerrarSesion]);

  const valor = useMemo<ValorAuth>(
    () => ({
      usuario: sesion?.usuario ?? null,
      autenticado: sesion !== null,
      http,
      iniciarSesion,
      cerrarSesion,
      tienePermiso: (...permisos: string[]) => !!sesion && permisos.every((p) => sesion.usuario.permisos.includes(p)),
      aviso,
      expiraEn: sesion?.expiraEn ?? null,
    }),
    [sesion, http, iniciarSesion, cerrarSesion, aviso],
  );

  return <AuthContexto.Provider value={valor}>{children}</AuthContexto.Provider>;
}

export function useAuth(): ValorAuth {
  const valor = useContext(AuthContexto);
  if (!valor) throw new Error('useAuth debe usarse dentro de <AuthProvider>.');
  return valor;
}

/** Nombres de los permisos que usa el cliente (los mismos de `Permisos` en el servidor). */
export const PERMISOS = {
  productosVer: 'Productos.Ver',
  productosCrear: 'Productos.Crear',
  categoriasVer: 'Categorias.Ver',
  clientesVer: 'Clientes.Ver',
  clientesCrear: 'Clientes.Crear',
  ventasCrear: 'Ventas.Crear',
  facturacionEmitir: 'Facturacion.Emitir',
  facturacionVer: 'Facturacion.Ver',
} as const;
