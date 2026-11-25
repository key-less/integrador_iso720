import { screen, waitFor, within } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { VentaSolicitud } from './api/tipos';
import { AVISO_SESION_EXPIRADA } from './auth/AuthContext';
import {
  CLIENTE,
  FACTURA,
  PRODUCTO,
  crearApiFalsa,
  iniciarSesion,
  json,
  problema,
  renderizarApp,
  tokenDe,
  type SolicitudRegistrada,
} from './test/apiFalsa';

const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/;

const paginado = <T,>(items: T[]) => ({ items, pagina: 1, tamanoPagina: 20, totalPaginas: 1, totalRegistros: items.length });

/** Manejadores comunes: login, catálogo, clientes y la factura 42. */
function manejadoresBase(permisos?: string[]) {
  return {
    'POST /api/auth/token': () => json(tokenDe(permisos)),
    'GET /api/productos': () => json(paginado([PRODUCTO])),
    'GET /api/productos/:id': () => json(PRODUCTO),
    'GET /api/clientes': () => json(paginado([CLIENTE])),
    'GET /api/facturas/42': () => json(FACTURA),
  };
}

const ventasEnviadas = (solicitudes: SolicitudRegistrada[]) =>
  solicitudes.filter((s) => s.metodo === 'POST' && s.ruta === '/api/ventas').map((s) => s.cuerpo as VentaSolicitud);

describe('ruta protegida y sesión', () => {
  it('sin sesión manda al login y, al entrar, vuelve a la pantalla que se pidió', async () => {
    const api = crearApiFalsa(manejadoresBase());
    const { usuario } = renderizarApp('/ventas/nueva', api.fetch);

    expect(await screen.findByRole('heading', { name: 'Iniciar sesión' })).toBeInTheDocument();
    await iniciarSesion(usuario, screen);

    expect(await screen.findByRole('heading', { name: 'Nueva venta' })).toBeInTheDocument();
    expect(api.solicitudes[0]).toMatchObject({ metodo: 'POST', ruta: '/api/auth/token' });
  });

  it('con sesión pero sin el permiso, muestra "Acceso restringido" en lugar de la pantalla', async () => {
    const api = crearApiFalsa(manejadoresBase(['Productos.Ver']));
    const { usuario } = renderizarApp('/ventas/nueva', api.fetch);

    await iniciarSesion(usuario, screen);

    expect(await screen.findByRole('heading', { name: 'Acceso restringido' })).toBeInTheDocument();
    // El menú tampoco ofrece la opción.
    expect(screen.queryByRole('link', { name: /Nueva venta/ })).not.toBeInTheDocument();
    expect(api.solicitudes.some((s) => s.ruta === '/api/clientes')).toBe(false);
  });

  it('las credenciales incorrectas se explican sin salir del login', async () => {
    const api = crearApiFalsa({
      'POST /api/auth/token': () => problema(401, { title: 'No autorizado', detail: 'Credenciales inválidas.' }),
    });
    const { usuario } = renderizarApp('/catalogo', api.fetch);

    await iniciarSesion(usuario, screen);

    expect(await screen.findByRole('alert')).toHaveTextContent('Correo o contraseña incorrectos.');
    expect(screen.getByLabelText('Contraseña')).toHaveValue('');
  });

  it('un 401 durante la sesión (token vencido o revocado) cierra la sesión y lo explica', async () => {
    const api = crearApiFalsa({ ...manejadoresBase(), 'GET /api/productos': () => problema(401, { title: 'No autorizado' }) });
    const { usuario } = renderizarApp('/catalogo', api.fetch);

    await iniciarSesion(usuario, screen);

    expect(await screen.findByText(AVISO_SESION_EXPIRADA)).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Iniciar sesión' })).toBeInTheDocument();
  });

  it('cerrar sesión descarta el token: las pantallas vuelven a pedir login', async () => {
    const api = crearApiFalsa(manejadoresBase());
    const { usuario } = renderizarApp('/catalogo', api.fetch);
    await iniciarSesion(usuario, screen);
    await screen.findByRole('heading', { name: 'Catálogo de productos' });

    await usuario.click(screen.getByRole('button', { name: 'Cerrar sesión' }));

    expect(await screen.findByRole('heading', { name: 'Iniciar sesión' })).toBeInTheDocument();
  });
});

describe('catálogo', () => {
  it('lista los productos con precio en RD$ y filtra por existencia', async () => {
    const api = crearApiFalsa(manejadoresBase());
    const { usuario } = renderizarApp('/catalogo', api.fetch);
    await iniciarSesion(usuario, screen);

    const fila = (await screen.findByRole('link', { name: 'Laptop Pro 14' })).closest('tr')!;
    expect(within(fila).getByText('RD$1,000.00')).toBeInTheDocument();

    await usuario.click(screen.getByRole('checkbox', { name: 'Solo con existencia' }));
    await waitFor(() => expect(api.solicitudes.some((s) => s.url.searchParams.get('soloConStock') === 'true')).toBe(true));
  });

  it('muestra el estado vacío', async () => {
    const api = crearApiFalsa({ ...manejadoresBase(), 'GET /api/productos': () => json(paginado([])) });
    const { usuario } = renderizarApp('/catalogo', api.fetch);
    await iniciarSesion(usuario, screen);

    expect(await screen.findByText('No hay productos que coincidan.')).toBeInTheDocument();
  });
});

describe('nueva venta', () => {
  /** Arma una venta: cliente Comercial Caribe + 1 Laptop a RD$1,000. */
  async function armarVenta(api: ReturnType<typeof crearApiFalsa>) {
    const { usuario } = renderizarApp('/ventas/nueva', api.fetch);
    await iniciarSesion(usuario, screen);

    await usuario.click(await screen.findByRole('button', { name: /Comercial Caribe SRL/ }));
    expect(screen.getByText('Crédito disponible').nextElementSibling).toHaveTextContent('RD$40,000.00');

    await usuario.type(screen.getByLabelText('Agregar producto'), 'Lap');
    await usuario.click(await screen.findByRole('button', { name: /Laptop Pro 14/ }));

    // Total de referencia: 1,000 + 18 % ITBIS.
    expect(screen.getByTestId('total-estimado')).toHaveTextContent('RD$1,180.00');
    expect(screen.getByText(/El total oficial lo calcula el servidor/)).toBeInTheDocument();
    return usuario;
  }

  it('no guarda el token en localStorage ni en sessionStorage', async () => {
    const api = crearApiFalsa(manejadoresBase());
    const { usuario } = renderizarApp('/ventas/nueva', api.fetch);
    await iniciarSesion(usuario, screen);
    await screen.findByLabelText('Agregar producto');

    for (const almacen of [window.localStorage, window.sessionStorage]) {
      const contenido = Array.from({ length: almacen.length }, (_, i) => almacen.getItem(almacen.key(i)!) ?? '').join('|');
      expect(contenido).not.toMatch(/token-de-prueba|eyJ/);
      expect(almacen.length).toBe(0);
    }
  });

  it('si la red falla, el reintento reutiliza la misma claveOperacion y no factura dos veces', async () => {
    let intentos = 0;
    const api = crearApiFalsa({
      ...manejadoresBase(),
      'POST /api/ventas': () => {
        intentos += 1;
        if (intentos === 1) throw new TypeError('Failed to fetch');
        return json(
          {
            ventaId: 10,
            numeroVenta: 'VEN-000010',
            facturaId: 42,
            numeroFactura: 'FAC-000042',
            encf: 'E310000000042',
            total: 1180,
            estadoDgii: 'Aceptado',
            esReintento: true,
            mensaje: 'La venta ya estaba registrada.',
          },
          200,
        );
      },
    });
    const usuario = await armarVenta(api);

    await usuario.click(screen.getByRole('button', { name: 'Emitir factura' }));

    expect(await screen.findByText('No sabemos si la venta se registró.')).toBeInTheDocument();
    // El carrito queda bloqueado para que el reintento sea exactamente la misma operación.
    expect(screen.getByLabelText('Cantidad de Laptop Pro 14')).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Emitir factura' })).toBeDisabled();

    await usuario.click(screen.getByRole('button', { name: 'Reintentar envío' }));

    expect(await screen.findByRole('heading', { name: 'Factura FAC-000042' })).toBeInTheDocument();
    expect(screen.getByText('La venta ya estaba registrada.', { selector: '.aviso__titulo' })).toBeInTheDocument();

    const [primera, segunda] = ventasEnviadas(api.solicitudes);
    expect(primera!.claveOperacion).toMatch(UUID);
    expect(segunda!.claveOperacion).toBe(primera!.claveOperacion);
    expect(segunda).toEqual({
      claveOperacion: primera!.claveOperacion,
      clienteId: 7,
      metodoPago: 'Efectivo',
      lineas: [{ productoId: 1, cantidad: 1, descuentoPorcentaje: 0 }],
    });
  });

  it('si el resultado quedó incierto y se sale de la pantalla, al volver el reintento conserva la misma claveOperacion', async () => {
    let intentos = 0;
    const api = crearApiFalsa({
      ...manejadoresBase(),
      'POST /api/ventas': () => {
        intentos += 1;
        if (intentos === 1) throw new TypeError('Failed to fetch');
        return json(
          {
            ventaId: 10,
            numeroVenta: 'VEN-000010',
            facturaId: 42,
            numeroFactura: 'FAC-000042',
            encf: 'E310000000042',
            total: 1180,
            estadoDgii: 'Aceptado',
            esReintento: true,
            mensaje: 'La venta ya estaba registrada.',
          },
          200,
        );
      },
    });
    const usuario = await armarVenta(api);
    await usuario.click(screen.getByRole('button', { name: 'Emitir factura' }));
    expect(await screen.findByText('No sabemos si la venta se registró.')).toBeInTheDocument();

    // Se va al catálogo y se vuelve: el intento incierto no puede olvidarse.
    await usuario.click(screen.getByRole('link', { name: 'Catálogo' }));
    await screen.findByRole('heading', { name: /Cat/ });
    await usuario.click(screen.getByRole('link', { name: /Nueva venta/ }));

    expect(await screen.findByText('No sabemos si la venta se registró.')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Emitir factura' })).toBeDisabled();
    await usuario.click(screen.getByRole('button', { name: 'Reintentar envío' }));
    expect(await screen.findByRole('heading', { name: 'Factura FAC-000042' })).toBeInTheDocument();

    const [primera, segunda] = ventasEnviadas(api.solicitudes);
    expect(segunda!.claveOperacion).toBe(primera!.claveOperacion);
  });

  it('un 422 se explica en lenguaje de negocio, deja corregir la venta y el reenvío usa otra clave', async () => {
    let intentos = 0;
    const api = crearApiFalsa({
      ...manejadoresBase(),
      'POST /api/ventas': () => {
        intentos += 1;
        if (intentos > 1) return problema(409, { title: 'Conflicto', codigo: 'Concurrencia', detail: 'Otro usuario modificó el producto.' });
        return problema(422, {
          title: 'Regla de negocio',
          detail: 'Stock insuficiente para Laptop Pro 14: disponible 0, solicitado 1.',
          codigo: 'StockInsuficiente',
        });
      },
    });
    const usuario = await armarVenta(api);

    await usuario.click(screen.getByRole('button', { name: 'Emitir factura' }));

    const alerta = await screen.findByRole('alert');
    expect(alerta).toHaveTextContent('No hay existencia suficiente de uno de los productos.');
    expect(alerta).toHaveTextContent('Stock insuficiente para Laptop Pro 14: disponible 0, solicitado 1.');
    expect(alerta).toHaveTextContent('Referencia para soporte');
    // Un rechazo es definitivo: el carrito se puede editar de nuevo.
    expect(screen.getByLabelText('Cantidad de Laptop Pro 14')).toBeEnabled();
    expect(screen.getByRole('button', { name: 'Emitir factura' })).toBeEnabled();

    await usuario.click(screen.getByRole('button', { name: 'Emitir factura' }));
    expect(await screen.findByText(/Otro usuario modificó los mismos datos/)).toBeInTheDocument();
    const [primera, segunda] = ventasEnviadas(api.solicitudes);
    expect(segunda!.claveOperacion).toMatch(UUID);
    expect(segunda!.claveOperacion).not.toBe(primera!.claveOperacion);
  });

  it('a crédito envía los días de crédito y una venta nueva (201) usa una clave distinta a la siguiente', async () => {
    const api = crearApiFalsa({
      ...manejadoresBase(),
      'POST /api/ventas': () =>
        json(
          {
            ventaId: 11,
            numeroVenta: 'VEN-000011',
            facturaId: 42,
            numeroFactura: 'FAC-000042',
            encf: 'E310000000042',
            total: 1180,
            estadoDgii: 'Aceptado',
            esReintento: false,
            mensaje: '',
          },
          201,
          { Location: '/api/facturas/42' },
        ),
    });
    const usuario = await armarVenta(api);

    await usuario.click(screen.getByRole('radio', { name: 'Crédito' }));
    const dias = screen.getByLabelText('Días de crédito');
    await usuario.clear(dias);
    await usuario.type(dias, '45');
    await usuario.click(screen.getByRole('button', { name: 'Emitir factura' }));

    expect(await screen.findByText('Venta registrada y factura emitida.')).toBeInTheDocument();
    const [venta] = ventasEnviadas(api.solicitudes);
    expect(venta).toMatchObject({ metodoPago: 'Credito', diasCredito: 45 });

    // La factura queda en "Emitidas en esta sesión".
    await usuario.click(within(screen.getByRole('navigation', { name: 'Principal' })).getByRole('link', { name: 'Facturas' }));
    expect(await screen.findByRole('link', { name: 'FAC-000042' })).toBeInTheDocument();
  });
});

describe('factura', () => {
  const crearUrl = vi.fn(() => 'blob:factura');
  const revocarUrl = vi.fn();
  const originales = { crear: URL.createObjectURL, revocar: URL.revokeObjectURL };

  beforeEach(() => {
    URL.createObjectURL = crearUrl;
    URL.revokeObjectURL = revocarUrl;
    // jsdom no implementa la navegación de un enlace de descarga.
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {});
  });

  afterEach(() => {
    URL.createObjectURL = originales.crear;
    URL.revokeObjectURL = originales.revocar;
  });

  it('muestra el detalle, el e-NCF y el estado ante la DGII', async () => {
    const api = crearApiFalsa(manejadoresBase());
    const { usuario } = renderizarApp('/facturas/42', api.fetch);
    await iniciarSesion(usuario, screen);

    expect(await screen.findByRole('heading', { name: 'Factura FAC-000042' })).toBeInTheDocument();
    expect(screen.getAllByText('E310000000042').length).toBeGreaterThan(0);
    expect(screen.getAllByText('DGII: Aceptado').length).toBeGreaterThan(0);
    expect(screen.getByText('trk-123')).toBeInTheDocument();
    expect(screen.getByTestId('total-factura')).toHaveTextContent('RD$2,360.00');
    expect(screen.getByText('Saldada')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Consultar el e-CF en la DGII' })).toHaveAttribute('rel', 'noopener noreferrer');
  });

  it('descarga el PDF con fetch + Bearer y lo entrega como blob', async () => {
    const api = crearApiFalsa({
      ...manejadoresBase(),
      'GET /api/facturas/42/pdf': () => new Response(new Blob(['%PDF-1.7'], { type: 'application/pdf' }), { headers: { 'Content-Type': 'application/pdf' } }),
    });
    const { usuario } = renderizarApp('/facturas/42', api.fetch);
    await iniciarSesion(usuario, screen);

    await usuario.click(await screen.findByRole('button', { name: 'Descargar PDF' }));

    await waitFor(() => expect(crearUrl).toHaveBeenCalledOnce());
    const pdf = api.solicitudes.find((s) => s.ruta === '/api/facturas/42/pdf')!;
    expect(pdf.encabezados.get('Authorization')).toBe('Bearer token-de-prueba');
    expect(HTMLAnchorElement.prototype.click).toHaveBeenCalled();
  });

  it('una factura inexistente o ajena (404) se muestra como "no encontrada", sin botón de reintentar', async () => {
    const api = crearApiFalsa(manejadoresBase());
    const { usuario } = renderizarApp('/facturas/999', api.fetch);
    await iniciarSesion(usuario, screen);

    expect(await screen.findByText('No se encontró lo que busca, o no tiene acceso a él.')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Reintentar' })).not.toBeInTheDocument();
  });
});
