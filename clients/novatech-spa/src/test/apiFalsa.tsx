import { render } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { vi } from 'vitest';
import { App } from '../App';
import type { ClienteApi, FacturaApi, ProductoApi, TokenRespuesta } from '../api/tipos';
import { AuthProvider } from '../auth/AuthContext';

/**
 * API falsa para las pruebas: la API real todavía no existe en este worktree, así que el cliente se prueba
 * contra el contrato JSON (sección 2.2) simulando `fetch`. Cada manejador recibe la solicitud y devuelve una
 * `Response`; lo que no tiene manejador responde 404 en problem+json, como la API.
 */

export const API = 'https://api.prueba';

export interface SolicitudRegistrada {
  metodo: string;
  ruta: string;
  url: URL;
  encabezados: Headers;
  cuerpo: unknown;
}

type Manejador = (s: SolicitudRegistrada) => Response | Promise<Response>;

export function json(datos: unknown, status = 200, encabezados: Record<string, string> = {}): Response {
  return new Response(JSON.stringify(datos), { status, headers: { 'Content-Type': 'application/json', ...encabezados } });
}

export function problema(status: number, datos: Record<string, unknown>): Response {
  return new Response(JSON.stringify({ status, traceId: '00-prueba-00', ...datos }), {
    status,
    headers: { 'Content-Type': 'application/problem+json' },
  });
}

export function crearApiFalsa(manejadores: Record<string, Manejador>) {
  const solicitudes: SolicitudRegistrada[] = [];
  const fetch = vi.fn(async (entrada: RequestInfo | URL, init?: RequestInit) => {
    const url = new URL(String(entrada));
    const metodo = (init?.method ?? 'GET').toUpperCase();
    const texto = typeof init?.body === 'string' ? init.body : undefined;
    const s: SolicitudRegistrada = {
      metodo,
      ruta: url.pathname,
      url,
      encabezados: new Headers(init?.headers),
      cuerpo: texto ? JSON.parse(texto) : undefined,
    };
    solicitudes.push(s);
    const manejador =
      manejadores[`${metodo} ${url.pathname}`] ??
      Object.entries(manejadores).find(([clave]) => {
        const [m, patron] = clave.split(' ');
        return m === metodo && patron?.includes(':') && new RegExp(`^${patron.replace(/:[^/]+/g, '[^/]+')}$`).test(url.pathname);
      })?.[1];
    if (!manejador) return problema(404, { title: 'No encontrado', detail: `Sin manejador para ${metodo} ${url.pathname}` });
    return manejador(s);
  });
  return { fetch: fetch as unknown as typeof globalThis.fetch, solicitudes, espia: fetch };
}

// ── Datos de ejemplo con la forma exacta del contrato ──────────────────────

export const PERMISOS_VENDEDOR = ['Productos.Ver', 'Clientes.Ver', 'Ventas.Crear', 'Facturacion.Emitir', 'Facturacion.Ver'];

export function tokenDe(permisos = PERMISOS_VENDEDOR, rol = 'Vendedor'): TokenRespuesta {
  return {
    accessToken: 'token-de-prueba',
    tokenType: 'Bearer',
    expiraEn: 1800,
    usuario: { id: 3, nombre: 'Vera Vendedora', email: 'vendedor@test.com', rol, permisos },
  };
}

export const PRODUCTO: ProductoApi = {
  id: 1,
  sku: 'LAP-001',
  nombre: 'Laptop Pro 14',
  descripcion: 'Laptop de 14 pulgadas',
  categoria: 'Computadoras',
  precio: 1000,
  stock: 5,
  stockMinimo: 2,
  activo: true,
};

export const CLIENTE: ClienteApi = {
  id: 7,
  tipoDocumento: 'RNC',
  numeroDocumento: '131000001',
  nombre: 'Comercial Caribe',
  razonSocial: 'Comercial Caribe SRL',
  email: 'compras@caribe.do',
  telefono: '809-555-0101',
  direccion: 'Av. Winston Churchill 100, Santo Domingo',
  limiteCredito: 50000,
  saldoPendiente: 10000,
  creditoDisponible: 40000,
  tieneCuentasVencidas: false,
  tipoComprobante: 'CreditoFiscal',
};

export const FACTURA: FacturaApi = {
  id: 42,
  numeroFactura: 'FAC-000042',
  encf: 'E310000000042',
  tipoComprobante: 'CreditoFiscal',
  fechaEmision: '2026-11-21T14:03:00Z',
  fechaVencimiento: null,
  estado: 'Emitida',
  metodoPago: 'Efectivo',
  cliente: { id: 7, nombre: 'Comercial Caribe SRL', documento: 'RNC 131000001' },
  vendedor: 'Vera Vendedora',
  lineas: [{ producto: 'Laptop Pro 14', sku: 'LAP-014', cantidad: 2, precioUnitario: 1000, descuento: 0, itbis: 360, total: 2000 }],
  subTotal: 2000,
  descuentoTotal: 0,
  itbis: 360,
  total: 2360,
  saldoPendiente: 0,
  comprobante: {
    encf: 'E310000000042',
    estadoDgii: 'Aceptado',
    trackId: 'trk-123',
    codigoSeguridad: 'A1B2C3',
    fechaFirma: '2026-11-21T14:03:05Z',
    urlConsulta: 'https://ecf.dgii.gov.do/consulta?encf=E310000000042',
  },
  pagos: [{ fecha: '2026-11-21T14:03:00Z', monto: 2360, metodoPago: 'Efectivo', referencia: null, usuario: 'Vera Vendedora' }],
  notasCredito: [],
};

/** Monta la aplicación completa (rutas reales) en una URL inicial, con la API falsa. */
export function renderizarApp(ruta: string, fetch: typeof globalThis.fetch) {
  const usuario = userEvent.setup();
  const resultado = render(
    <AuthProvider fetch={fetch} apiUrl={API}>
      <MemoryRouter initialEntries={[ruta]}>
        <App />
      </MemoryRouter>
    </AuthProvider>,
  );
  return { ...resultado, usuario };
}

/** Completa el formulario de login (la única manera de tener sesión: el token vive solo en memoria). */
export async function iniciarSesion(usuario: ReturnType<typeof userEvent.setup>, pantalla: typeof import('@testing-library/react').screen) {
  await usuario.type(await pantalla.findByLabelText('Correo electrónico'), 'vendedor@test.com');
  await usuario.type(pantalla.getByLabelText('Contraseña'), 'NovaPass2026*');
  await usuario.click(pantalla.getByRole('button', { name: 'Entrar' }));
}
