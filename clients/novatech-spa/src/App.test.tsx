import { screen, waitFor, within } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { VentaSolicitud } from './api/tipos';
import { AVISO_SESION_EXPIRADA } from './auth/AuthContext';
import { desafioDe } from './auth/inicioSesionUnico';
import {
  CLIENTE,
  CODIGO,
  FACTURA,
  PERMISOS_SUPERVISOR,
  PERMISOS_VENDEDOR,
  PRODUCTO,
  SISTEMA,
  VENTA,
  crearApiFalsa,
  esperarRedireccion,
  iniciarSesion,
  volverDeLaWeb,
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
    'POST /api/auth/intercambio': () => json(tokenDe(permisos)),
    'GET /api/productos': () => json(paginado([PRODUCTO])),
    'GET /api/productos/:id': () => json(PRODUCTO),
    'GET /api/clientes': () => json(paginado([CLIENTE])),
    'GET /api/facturas/42': () => json(FACTURA),
    'GET /api/ventas/10': () => json(VENTA),
  };
}

/** Respuesta de `POST /api/ventas`: la venta queda pendiente de autorización. */
const pendiente = (esReintento: boolean, mensaje = '') => ({
  ventaId: 10,
  numeroVenta: 'VEN-000010',
  estado: 'Pendiente',
  total: 1180,
  esReintento,
  mensaje,
});

const ventasEnviadas = (solicitudes: SolicitudRegistrada[]) =>
  solicitudes.filter((s) => s.metodo === 'POST' && s.ruta === '/api/ventas').map((s) => s.cuerpo as VentaSolicitud);

describe('ruta protegida y sesión', () => {
  it('sin sesión va al login único de NovaTech con PKCE y, al volver, abre la pantalla que se pidió', async () => {
    const api = crearApiFalsa(manejadoresBase());
    const { usuario } = renderizarApp('/ventas/nueva', api.fetch);

    expect(await screen.findByRole('heading', { name: 'Iniciar sesión' })).toBeInTheDocument();
    const autorizar = await esperarRedireccion('Account/AutorizarSpa');
    expect(autorizar.searchParams.get('state')).toMatch(/^[A-Za-z0-9_-]{43}$/);
    expect(autorizar.searchParams.get('desafio')).toMatch(/^[A-Za-z0-9_-]{43}$/);
    await iniciarSesion(usuario, screen);

    expect(await screen.findByRole('heading', { name: 'Nueva venta' })).toBeInTheDocument();
    const canje = api.solicitudes[0]!;
    expect(canje).toMatchObject({ metodo: 'POST', ruta: '/api/auth/intercambio' });
    const { codigo, verificador } = canje.cuerpo as { codigo: string; verificador: string };
    expect(codigo).toBe(CODIGO);
    expect(await desafioDe(verificador)).toBe(autorizar.searchParams.get('desafio'));
  });

  it('una respuesta con otro state no se canjea (protege contra códigos ajenos)', async () => {
    const api = crearApiFalsa(manejadoresBase());
    renderizarApp('/catalogo', api.fetch);

    await volverDeLaWeb(CODIGO, 'state-de-otra-pestana-0000000000000000000');

    expect(await screen.findByRole('alert')).toHaveTextContent('no corresponde a esta pestaña');
    expect(api.solicitudes).toHaveLength(0);
    expect(screen.getByRole('button', { name: 'Intentar de nuevo' })).toBeInTheDocument();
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

  it('un código rechazado (vencido o usado) se explica y permite volver a intentarlo', async () => {
    const api = crearApiFalsa({
      'POST /api/auth/intercambio': () => problema(401, { title: 'No autenticado', detail: 'El código de acceso no es válido, venció o ya se usó.' }),
    });
    const { usuario, externas } = renderizarApp('/catalogo', api.fetch);

    await iniciarSesion(usuario, screen);

    expect(await screen.findByRole('alert')).toHaveTextContent('El código de acceso no es válido, venció o ya se usó.');
    await usuario.click(screen.getByRole('button', { name: 'Intentar de nuevo' }));
    await waitFor(() => expect(externas.filter((u) => u.includes('AutorizarSpa'))).toHaveLength(2));
  });

  it('un 401 durante la sesión (token vencido o revocado) cierra la sesión y lo explica', async () => {
    const api = crearApiFalsa({ ...manejadoresBase(), 'GET /api/productos': () => problema(401, { title: 'No autorizado' }) });
    const { usuario } = renderizarApp('/catalogo', api.fetch);

    await iniciarSesion(usuario, screen);

    expect(await screen.findByText(AVISO_SESION_EXPIRADA)).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Iniciar sesión' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Continuar con NovaTech' })).toBeEnabled();
  });

  it('el menú enlaza al sistema completo (web MVC) en el servidor de la API', async () => {
    const api = crearApiFalsa(manejadoresBase());
    const { usuario } = renderizarApp('/catalogo', api.fetch);
    await iniciarSesion(usuario, screen);
    await screen.findByRole('heading', { name: 'Catálogo de productos' });

    const enlace = within(screen.getByRole('navigation', { name: 'Principal' })).getByRole('link', { name: /Sistema completo/ });
    expect(enlace).toHaveAttribute('href', 'https://localhost:7180/');
  });

  it('cerrar sesión descarta el token y confirma el cierre de la sesión de NovaTech en la Web', async () => {
    const api = crearApiFalsa(manejadoresBase());
    const { usuario, externas } = renderizarApp('/catalogo', api.fetch);
    await iniciarSesion(usuario, screen);
    await screen.findByRole('heading', { name: 'Catálogo de productos' });

    await usuario.click(screen.getByRole('button', { name: 'Cerrar sesión' }));

    expect((await esperarRedireccion('Account/Logout')).href).toBe(`${SISTEMA}Account/Logout`);
    expect(screen.queryByRole('heading', { name: 'Catálogo de productos' })).not.toBeInTheDocument();
    await new Promise((r) => setTimeout(r, 50));
    expect(externas.at(-1)).toBe(`${SISTEMA}Account/Logout`);
    expect(externas.filter((u) => u.includes('AutorizarSpa'))).toHaveLength(1);
  });
});

describe('catálogo', () => {
  it('lista los productos con precio en RD$ y filtra por existencia', async () => {
    const api = crearApiFalsa(manejadoresBase());
    const { usuario } = renderizarApp('/catalogo', api.fetch);
    await iniciarSesion(usuario, screen);

    const fila = (await screen.findByRole('link', { name: 'Laptop Pro 14' })).closest('tr')!;
    expect(within(fila).getByText('RD$1,000.00')).toBeInTheDocument();

    expect(within(screen.getByLabelText('Existencia')).queryByRole('option', { name: 'Bajo mínimo' })).not.toBeInTheDocument();
    await usuario.selectOptions(screen.getByLabelText('Existencia'), 'Agotados');
    await waitFor(() => expect(api.solicitudes.some((s) => s.url.searchParams.get('existencia') === 'Agotados')).toBe(true));
  });

  it('por defecto pide también los inactivos y los muestra con su insignia, sin permitir agregarlos', async () => {
    const descontinuado = { ...PRODUCTO, id: 9, sku: 'OLD-1', nombre: 'Monitor descontinuado', disponible: false, activo: false };
    const api = crearApiFalsa({ ...manejadoresBase(), 'GET /api/productos': () => json(paginado([PRODUCTO, descontinuado])) });
    const { usuario } = renderizarApp('/catalogo', api.fetch);
    await iniciarSesion(usuario, screen);

    const fila = (await screen.findByRole('link', { name: 'Monitor descontinuado' })).closest('tr')!;
    expect(within(fila).getByText('Inactivo')).toBeInTheDocument();
    expect(within(fila).getByRole('button', { name: 'Agregar Monitor descontinuado al carrito' })).toBeDisabled();
    const pedido = api.solicitudes.find((s) => s.ruta === '/api/productos')!;
    expect(pedido.url.searchParams.get('estado')).toBe('Todos');
    expect(pedido.url.searchParams.has('existencia')).toBe(false);
  });

  it('filtra por estado y categoría, y «Limpiar filtros» vuelve a los valores iniciales', async () => {
    const api = crearApiFalsa({
      ...manejadoresBase([...PERMISOS_VENDEDOR, 'Categorias.Ver']),
      'GET /api/categorias': () => json([{ id: 3, nombre: 'Monitores' }]),
    });
    const { usuario } = renderizarApp('/catalogo', api.fetch);
    await iniciarSesion(usuario, screen);
    await screen.findByRole('link', { name: 'Laptop Pro 14' });
    const ultimoPedido = () => api.solicitudes.filter((s) => s.ruta === '/api/productos').at(-1)!.url.searchParams;

    await usuario.selectOptions(screen.getByLabelText('Estado'), 'Activos');
    await waitFor(() => expect(ultimoPedido().has('estado')).toBe(false));
    await usuario.selectOptions(await screen.findByLabelText('Categoría'), 'Monitores');
    await waitFor(() => expect(ultimoPedido().get('categoriaId')).toBe('3'));

    await usuario.click(screen.getByRole('button', { name: 'Limpiar filtros' }));
    await waitFor(() => expect(ultimoPedido().get('estado')).toBe('Todos'));
    expect(ultimoPedido().has('categoriaId')).toBe(false);
    expect(screen.queryByRole('button', { name: 'Limpiar filtros' })).not.toBeInTheDocument();
  });

  it('muestra solo Disponible o Agotado, nunca la cantidad en existencia, y no deja agregar lo agotado', async () => {
    const agotado = { ...PRODUCTO, id: 2, sku: 'MON-002', nombre: 'Monitor 27', disponible: false };
    const api = crearApiFalsa({ ...manejadoresBase(), 'GET /api/productos': () => json(paginado([PRODUCTO, agotado])) });
    const { usuario } = renderizarApp('/catalogo', api.fetch);
    await iniciarSesion(usuario, screen);

    const fila = (await screen.findByRole('link', { name: 'Laptop Pro 14' })).closest('tr')!;
    const filaAgotada = screen.getByRole('link', { name: 'Monitor 27' }).closest('tr')!;
    expect(within(fila).getByText('Disponible')).toBeInTheDocument();
    expect(within(filaAgotada).getByText('Agotado')).toBeInTheDocument();
    expect(screen.queryByRole('columnheader', { name: 'Existencia' })).not.toBeInTheDocument();
    expect(within(filaAgotada).getByRole('button', { name: 'Agregar Monitor 27 al carrito' })).toBeDisabled();
    expect(within(fila).getByRole('button', { name: 'Agregar Laptop Pro 14 al carrito' })).toBeEnabled();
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
        return json(pendiente(true, 'La venta ya estaba registrada.'), 200);
      },
    });
    const usuario = await armarVenta(api);

    await usuario.click(screen.getByRole('button', { name: 'Enviar a autorización' }));

    expect(await screen.findByText('No sabemos si la venta se registró.')).toBeInTheDocument();
    // El carrito queda bloqueado para que el reintento sea exactamente la misma operación.
    expect(screen.getByLabelText('Cantidad de Laptop Pro 14')).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Enviar a autorización' })).toBeDisabled();

    await usuario.click(screen.getByRole('button', { name: 'Reintentar envío' }));

    expect(await screen.findByRole('heading', { name: 'Venta VEN-000010' })).toBeInTheDocument();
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
        return json(pendiente(true, 'La venta ya estaba registrada.'), 200);
      },
    });
    const usuario = await armarVenta(api);
    await usuario.click(screen.getByRole('button', { name: 'Enviar a autorización' }));
    expect(await screen.findByText('No sabemos si la venta se registró.')).toBeInTheDocument();

    // Se va al catálogo y se vuelve: el intento incierto no puede olvidarse.
    await usuario.click(screen.getByRole('link', { name: 'Catálogo' }));
    await screen.findByRole('heading', { name: /Cat/ });
    await usuario.click(screen.getByRole('link', { name: /Nueva venta/ }));

    expect(await screen.findByText('No sabemos si la venta se registró.')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Enviar a autorización' })).toBeDisabled();
    await usuario.click(screen.getByRole('button', { name: 'Reintentar envío' }));
    expect(await screen.findByRole('heading', { name: 'Venta VEN-000010' })).toBeInTheDocument();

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

    await usuario.click(screen.getByRole('button', { name: 'Enviar a autorización' }));

    const alerta = await screen.findByRole('alert');
    expect(alerta).toHaveTextContent('No hay existencia suficiente de uno de los productos.');
    expect(alerta).toHaveTextContent('Stock insuficiente para Laptop Pro 14: disponible 0, solicitado 1.');
    expect(alerta).toHaveTextContent('Referencia para soporte');
    // Un rechazo es definitivo: el carrito se puede editar de nuevo.
    expect(screen.getByLabelText('Cantidad de Laptop Pro 14')).toBeEnabled();
    expect(screen.getByRole('button', { name: 'Enviar a autorización' })).toBeEnabled();

    await usuario.click(screen.getByRole('button', { name: 'Enviar a autorización' }));
    expect(await screen.findByText(/Otro usuario modificó los mismos datos/)).toBeInTheDocument();
    const [primera, segunda] = ventasEnviadas(api.solicitudes);
    expect(segunda!.claveOperacion).toMatch(UUID);
    expect(segunda!.claveOperacion).not.toBe(primera!.claveOperacion);
  });

  it('a crédito envía los días de crédito y la venta queda pendiente, sin factura, hasta que la autoricen', async () => {
    const api = crearApiFalsa({
      ...manejadoresBase(),
      'POST /api/ventas': () => json(pendiente(false), 202, { Location: '/api/ventas/10' }),
    });
    const usuario = await armarVenta(api);

    await usuario.click(screen.getByRole('radio', { name: 'Crédito' }));
    const dias = screen.getByLabelText('Días de crédito');
    await usuario.clear(dias);
    await usuario.type(dias, '45');
    await usuario.click(screen.getByRole('button', { name: 'Enviar a autorización' }));

    expect(await screen.findByText('Venta enviada a autorización.')).toBeInTheDocument();
    expect(screen.getByText('Espera la autorización de un supervisor. Nadie autoriza su propia venta.')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Autorizar y emitir factura' })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Rechazar venta' })).not.toBeInTheDocument();
    const [venta] = ventasEnviadas(api.solicitudes);
    expect(venta).toMatchObject({ metodoPago: 'Credito', diasCredito: 45 });
    expect(api.solicitudes.some((s) => s.ruta.startsWith('/api/facturas'))).toBe(false);
  });
});

describe('autorización de ventas', () => {
  const porAutorizar = { ...VENTA, puedeAutorizar: true, puedeRechazar: true };

  it('el supervisor abre su cola de pendientes, autoriza la venta y llega a la factura emitida', async () => {
    const api = crearApiFalsa({
      ...manejadoresBase(PERMISOS_SUPERVISOR),
      'GET /api/ventas': () => json(paginado([{ ...VENTA, cliente: 'Comercial Caribe SRL', numeroFactura: null }])),
      'GET /api/ventas/10': () => json(porAutorizar),
      'POST /api/ventas/10/autorizar': () =>
        json({
          ventaId: 10,
          numeroVenta: 'VEN-000010',
          facturaId: 42,
          numeroFactura: 'FAC-000042',
          encf: 'E310000000042',
          total: 1180,
          estadoDgii: 'Aceptado',
          esReintento: false,
          mensaje: '',
        }),
    });
    const { usuario } = renderizarApp('/ventas', api.fetch);
    await iniciarSesion(usuario, screen);

    expect(await screen.findByRole('heading', { name: 'Ventas por autorizar' })).toBeInTheDocument();
    await waitFor(() =>
      expect(api.solicitudes.some((s) => s.ruta === '/api/ventas' && s.url.searchParams.get('estado') === 'Pendiente')).toBe(true),
    );
    await usuario.click(await screen.findByRole('link', { name: 'VEN-000010' }));
    expect(await screen.findByTestId('total-venta')).toHaveTextContent('RD$1,180.00');

    await usuario.click(screen.getByRole('button', { name: 'Autorizar y emitir factura' }));

    expect(await screen.findByText('Venta autorizada y factura emitida.')).toBeInTheDocument();
    expect(api.solicitudes.find((s) => s.ruta === '/api/ventas/10/autorizar')!.cuerpo).toEqual({ totalConfirmado: 1180 });
    await usuario.click(within(screen.getByRole('navigation', { name: 'Principal' })).getByRole('link', { name: 'Facturas' }));
    expect(await screen.findByRole('link', { name: 'FAC-000042' })).toBeInTheDocument();
  });

  it('rechazar exige un motivo, lo envía y la venta queda rechazada con ese motivo', async () => {
    let rechazada = false;
    const revisada = {
      ...VENTA,
      estado: 'Rechazada',
      motivoRechazo: 'Cliente sin documentos',
      revisadaPor: 'Sara Supervisora',
      fechaRevision: '2026-12-03T15:00:00Z',
    };
    const api = crearApiFalsa({
      ...manejadoresBase(PERMISOS_SUPERVISOR),
      'GET /api/ventas/10': () => json(rechazada ? revisada : porAutorizar),
      'POST /api/ventas/10/rechazar': () => {
        rechazada = true;
        return json(revisada);
      },
    });
    const { usuario } = renderizarApp('/ventas/10', api.fetch);
    await iniciarSesion(usuario, screen);

    const boton = await screen.findByRole('button', { name: 'Rechazar venta' });
    await usuario.type(screen.getByLabelText('Motivo del rechazo'), 'No');
    expect(boton).toBeDisabled();
    await usuario.clear(screen.getByLabelText('Motivo del rechazo'));
    await usuario.type(screen.getByLabelText('Motivo del rechazo'), '  Cliente sin documentos  ');
    await usuario.click(boton);

    expect(await screen.findByText('Venta rechazada.')).toBeInTheDocument();
    expect(screen.getByText('Cliente sin documentos')).toBeInTheDocument();
    expect(api.solicitudes.find((s) => s.ruta === '/api/ventas/10/rechazar')!.cuerpo).toEqual({ motivo: 'Cliente sin documentos' });
    expect(screen.queryByRole('button', { name: 'Autorizar y emitir factura' })).not.toBeInTheDocument();
  });

  it('si el servidor niega la autorización (403, regla de los cuatro ojos), lo explica y no factura', async () => {
    const api = crearApiFalsa({
      ...manejadoresBase(PERMISOS_SUPERVISOR),
      'GET /api/ventas/10': () => json(porAutorizar),
      'POST /api/ventas/10/autorizar': () =>
        problema(403, { title: 'Prohibido', codigo: 'AutorizacionNoPermitida', detail: 'No puede autorizar su propia venta.' }),
    });
    const { usuario } = renderizarApp('/ventas/10', api.fetch);
    await iniciarSesion(usuario, screen);

    await usuario.click(await screen.findByRole('button', { name: 'Autorizar y emitir factura' }));

    const alerta = await screen.findByRole('alert');
    expect(alerta).toHaveTextContent('Debe autorizarla otra persona con permiso.');
    expect(alerta).toHaveTextContent('No puede autorizar su propia venta.');
    expect(screen.getByRole('heading', { name: 'Venta VEN-000010' })).toBeInTheDocument();
  });

  it('el vendedor ve "Mis ventas" y no tiene acceso a autorizar', async () => {
    const api = crearApiFalsa({ ...manejadoresBase(), 'GET /api/ventas': () => json(paginado([])) });
    const { usuario } = renderizarApp('/ventas', api.fetch);
    await iniciarSesion(usuario, screen);

    expect(await screen.findByRole('heading', { name: 'Mis ventas' })).toBeInTheDocument();
    expect(within(screen.getByRole('navigation', { name: 'Principal' })).getByRole('link', { name: 'Mis ventas' })).toBeInTheDocument();
    await waitFor(() => expect(api.solicitudes.some((s) => s.ruta === '/api/ventas')).toBe(true));
    expect(api.solicitudes.find((s) => s.ruta === '/api/ventas')!.url.searchParams.has('estado')).toBe(false);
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
