import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { crearClienteApi, type ClienteHttp } from '../api/cliente';
import { canjearCodigo } from '../api/endpoints';
import type { UsuarioApi } from '../api/tipos';
import { API_URL, URL_SISTEMA_COMPLETO } from '../config';
import { prepararInicioSesion, tomarPendiente } from './inicioSesionUnico';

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
  /** Lleva al login único de NovaTech (la Web); al volver, la SPA abre `destino`. */
  iniciarSesion(destino: string): Promise<void>;
  /** Canjea el código que devolvió la Web; al terminar, `destinoInicio` dice a qué ruta se quería ir. */
  completarInicioSesion(codigo: string, state: string): Promise<void>;
  destinoInicio: string;
  /** Descarta el token de esta pestaña (vencimiento o 401). */
  cerrarSesion(aviso?: string): void;
  /** Cierra la sesión de NovaTech completa: descarta el token y confirma el cierre en la Web. */
  salir(): void;
  /** Hay un cierre de sesión en curso: el login no debe iniciar otro acceso mientras el navegador sale hacia la Web. */
  saliendo: boolean;
  tienePermiso(...permisos: string[]): boolean;
  /** Mensaje para la pantalla de login (p. ej. "su sesión expiró"). */
  aviso: string | null;
  expiraEn: number | null;
}

const AuthContexto = createContext<ValorAuth | null>(null);

export const AVISO_SESION_EXPIRADA = 'Su sesión expiró o fue revocada. Inicie sesión de nuevo.';

export class ErrorInicioSesion extends Error {}

interface Props {
  children: ReactNode;
  /** Inyectables para las pruebas. */
  fetch?: typeof fetch;
  apiUrl?: string;
  urlSistema?: string;
  navegarExterno?: (url: string) => void;
}

/**
 * Sesión en memoria. El token NO se guarda en localStorage ni sessionStorage: un script inyectado (XSS)
 * podría leerlo de ahí. Al recargar, la SPA vuelve a pedir un código a la Web, que lo emite sin pedir la
 * contraseña mientras su sesión siga abierta.
 */
export function AuthProvider({ children, fetch: fetchImpl, apiUrl, urlSistema, navegarExterno }: Props) {
  const [sesion, setSesion] = useState<Sesion | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [destinoInicio, setDestinoInicio] = useState('/catalogo');
  const [saliendo, setSaliendo] = useState(false);
  // El cliente HTTP se crea una vez y lee el token de esta ref en cada solicitud.
  const tokenRef = useRef<string | null>(null);
  const sistema = urlSistema ?? URL_SISTEMA_COMPLETO;
  const irA = useCallback((url: string) => (navegarExterno ?? ((u: string) => window.location.assign(u)))(url), [navegarExterno]);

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

  const iniciarSesion = useCallback(async (destino: string) => irA(await prepararInicioSesion(sistema, destino)), [irA, sistema]);

  const completarInicioSesion = useCallback(
    async (codigo: string, state: string) => {
      const pendiente = tomarPendiente(state);
      if (!pendiente) throw new ErrorInicioSesion('La respuesta del inicio de sesión no corresponde a esta pestaña o ya se usó.');
      const r = await canjearCodigo(http, codigo, pendiente.verificador);
      tokenRef.current = r.accessToken;
      setAviso(null);
      setDestinoInicio(pendiente.destino);
      setSesion({
        token: r.accessToken,
        usuario: r.usuario,
        expiraEn: Date.now() + r.expiraEn * 1000,
      });
    },
    [http],
  );

  const salir = useCallback(() => {
    setSaliendo(true);
    cerrarSesion();
    irA(new URL('Account/Logout', sistema).href);
  }, [cerrarSesion, irA, sistema]);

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
      completarInicioSesion,
      destinoInicio,
      cerrarSesion,
      salir,
      saliendo,
      tienePermiso: (...permisos: string[]) => !!sesion && permisos.every((p) => sesion.usuario.permisos.includes(p)),
      aviso,
      expiraEn: sesion?.expiraEn ?? null,
    }),
    [sesion, http, iniciarSesion, completarInicioSesion, destinoInicio, cerrarSesion, salir, saliendo, aviso],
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
  ventasVerPropias: 'Ventas.VerPropias',
  ventasAutorizar: 'Ventas.Autorizar',
  facturacionVer: 'Facturacion.Ver',
} as const;
