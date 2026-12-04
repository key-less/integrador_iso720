import { describe, expect, it, vi } from 'vitest';
import { API, crearApiFalsa, json, problema } from '../test/apiFalsa';
import { construirUrl, crearClienteApi } from './cliente';
import { autorizarVenta, canjearCodigo, rechazarVenta, solicitarVenta } from './endpoints';
import { ApiError, ErrorRed, explicarRechazo } from './errores';

function cliente(fetch: typeof globalThis.fetch, token: string | null = 'abc', alNoAutorizado = vi.fn()) {
  return { http: crearClienteApi({ baseUrl: API, obtenerToken: () => token, alNoAutorizado, fetch }), alNoAutorizado };
}

describe('construirUrl', () => {
  it('omite los parámetros vacíos y respeta la barra final de la base', () => {
    expect(construirUrl('https://x/', '/api/productos', { q: '', categoriaId: undefined, soloConStock: true, pagina: 2 })).toBe(
      'https://x/api/productos?soloConStock=true&pagina=2',
    );
    expect(construirUrl('https://x', 'api/clientes')).toBe('https://x/api/clientes');
  });
});

describe('cliente HTTP', () => {
  it('envía el token como Bearer y no manda cookies', async () => {
    const api = crearApiFalsa({ 'GET /api/productos/1': () => json({ id: 1 }) });
    const { http } = cliente(api.fetch, 'mi-token');

    await http.get('/api/productos/1');

    expect(api.solicitudes[0]!.encabezados.get('Authorization')).toBe('Bearer mi-token');
    const init = api.espia.mock.calls[0]![1] as RequestInit;
    expect(init.credentials).toBe('omit');
  });

  it('lee el token en cada solicitud (si cambia, usa el nuevo)', async () => {
    const api = crearApiFalsa({ 'GET /api/x': () => json({}) });
    let token = 'uno';
    const http = crearClienteApi({ baseUrl: API, obtenerToken: () => token, fetch: api.fetch });

    await http.get('/api/x');
    token = 'dos';
    await http.get('/api/x');

    expect(api.solicitudes.map((s) => s.encabezados.get('Authorization'))).toEqual(['Bearer uno', 'Bearer dos']);
  });

  it('el canje del código es anónimo: no envía Bearer y su 401 no cierra la sesión', async () => {
    const api = crearApiFalsa({
      'POST /api/auth/intercambio': () => problema(401, { title: 'No autenticado', detail: 'El código de acceso no es válido.' }),
    });
    const { http, alNoAutorizado } = cliente(api.fetch, 'token-viejo');

    const error = await canjearCodigo(http, 'codigo', 'verificador').catch((e: unknown) => e);

    expect(error).toBeInstanceOf(ApiError);
    expect((error as ApiError).status).toBe(401);
    expect(api.solicitudes[0]!.encabezados.has('Authorization')).toBe(false);
    expect(api.solicitudes[0]!.cuerpo).toEqual({ codigo: 'codigo', verificador: 'verificador' });
    expect(alNoAutorizado).not.toHaveBeenCalled();
  });

  it('un 401 en una solicitud autenticada avisa para cerrar la sesión', async () => {
    const api = crearApiFalsa({ 'GET /api/productos': () => problema(401, { title: 'No autorizado' }) });
    const { http, alNoAutorizado } = cliente(api.fetch);

    await expect(http.get('/api/productos')).rejects.toMatchObject({ status: 401 });
    expect(alNoAutorizado).toHaveBeenCalledOnce();
  });

  it('un 403 no cierra la sesión (el usuario sigue siendo válido, solo no tiene permiso)', async () => {
    const api = crearApiFalsa({ 'POST /api/ventas': () => problema(403, { title: 'Prohibido' }) });
    const { http, alNoAutorizado } = cliente(api.fetch);

    const error = (await http.post('/api/ventas', {}).catch((e: unknown) => e)) as ApiError;

    expect(error.status).toBe(403);
    expect(error.explicacion).toMatch(/no tiene permiso/i);
    expect(alNoAutorizado).not.toHaveBeenCalled();
  });

  it('traduce un 422 problem+json a un mensaje de negocio, conservando el detail y el código', async () => {
    const api = crearApiFalsa({
      'POST /api/ventas': () =>
        problema(422, {
          title: 'Regla de negocio',
          detail: 'Stock insuficiente para Laptop Pro 14: disponible 1, solicitado 3.',
          codigo: 'StockInsuficiente',
        }),
    });
    const { http } = cliente(api.fetch);

    const error = (await http.post('/api/ventas', { lineas: [] }).catch((e: unknown) => e)) as ApiError;

    expect(error).toBeInstanceOf(ApiError);
    expect(error.status).toBe(422);
    expect(error.codigo).toBe('StockInsuficiente');
    expect(error.detalle).toBe('Stock insuficiente para Laptop Pro 14: disponible 1, solicitado 3.');
    expect(error.explicacion).toBe(explicarRechazo('StockInsuficiente'));
    expect(error.explicacion).toMatch(/existencia suficiente/);
    expect(error.problema?.traceId).toBe('00-prueba-00');
  });

  it('un 422 de crédito explica que se cobre de contado', async () => {
    const api = crearApiFalsa({
      'POST /api/ventas': () => problema(422, { detail: 'Crédito excedido.', codigo: 'CreditoNoPermitido' }),
    });
    const { http } = cliente(api.fetch);

    const error = (await http.post('/api/ventas', {}).catch((e: unknown) => e)) as ApiError;

    expect(error.explicacion).toMatch(/no puede comprar a crédito/i);
  });

  it.each([
    [409, 'Concurrencia', /al mismo tiempo/],
    [503, 'SecuenciaAgotada', /secuencia de comprobantes/],
    [500, 'ErrorEmision', /no se pudo emitir/],
  ])('un %i con codigo %s se explica según el código de negocio', async (status, codigo, patron) => {
    const api = crearApiFalsa({ 'POST /api/ventas': () => problema(status, { detail: 'Detalle del servidor.', codigo }) });
    const { http } = cliente(api.fetch);

    const error = (await http.post('/api/ventas', {}).catch((e: unknown) => e)) as ApiError;

    expect(error.status).toBe(status);
    expect(error.codigo).toBe(codigo);
    expect(error.explicacion).toMatch(patron);
  });

  it('un 409 sin código (clave ya usada por otra operación) no se presenta como concurrencia', async () => {
    const api = crearApiFalsa({ 'POST /api/ventas': () => problema(409, { detail: 'La clave ya existe.' }) });
    const { http } = cliente(api.fetch);

    const error = (await http.post('/api/ventas', {}).catch((e: unknown) => e)) as ApiError;

    expect(error.explicacion).toMatch(/conflicto/i);
  });

  it('un 422 con un código desconocido no rompe: usa un mensaje genérico', () => {
    expect(explicarRechazo('CodigoNuevo')).toMatch(/regla de negocio/);
    expect(explicarRechazo(null)).toMatch(/regla de negocio/);
  });

  it('expone los errores de campo de un ValidationProblemDetails (400)', async () => {
    const api = crearApiFalsa({
      'POST /api/ventas': () =>
        problema(400, {
          title: 'Datos no válidos',
          errors: { ClienteId: ['Seleccione un cliente'], Lineas: ['Agregue al menos un producto a la venta'] },
        }),
    });
    const { http } = cliente(api.fetch);

    const error = (await http.post('/api/ventas', {}).catch((e: unknown) => e)) as ApiError;

    expect(error.mensajesValidacion).toEqual(['Seleccione un cliente', 'Agregue al menos un producto a la venta']);
  });

  it('tolera un error que no es JSON (por ejemplo, un 502 de un proxy en HTML)', async () => {
    const api = crearApiFalsa({ 'GET /api/x': () => new Response('<html>Bad gateway</html>', { status: 502, headers: { 'Content-Type': 'text/html' } }) });
    const { http } = cliente(api.fetch);

    const error = (await http.get('/api/x').catch((e: unknown) => e)) as ApiError;

    expect(error.status).toBe(502);
    expect(error.explicacion).toMatch(/servidor tuvo un problema/);
  });

  it('distingue la falta de respuesta (ErrorRed) de una respuesta de error', async () => {
    const fetch = vi.fn().mockRejectedValue(new TypeError('Failed to fetch')) as unknown as typeof globalThis.fetch;
    const { http, alNoAutorizado } = cliente(fetch);

    const error = await http.post('/api/ventas', {}).catch((e: unknown) => e);

    expect(error).toBeInstanceOf(ErrorRed);
    expect((error as ErrorRed).message).toMatch(/No se pudo conectar/);
    expect(alNoAutorizado).not.toHaveBeenCalled();
  });

  it('descarga binarios (PDF) con Bearer y los devuelve como Blob', async () => {
    const api = crearApiFalsa({
      'GET /api/facturas/42/pdf': () => new Response(new Blob(['%PDF-1.7'], { type: 'application/pdf' }), { status: 200, headers: { 'Content-Type': 'application/pdf' } }),
    });
    const { http } = cliente(api.fetch, 't');

    const pdf = await http.descargar('/api/facturas/42/pdf');

    expect(pdf.size).toBeGreaterThan(0);
    expect(api.solicitudes[0]!.encabezados.get('Authorization')).toBe('Bearer t');
    expect(api.solicitudes[0]!.encabezados.get('Accept')).toContain('application/pdf');
  });
});

describe('ventas con autorización', () => {
  it('202 es una venta nueva, pendiente de autorización', async () => {
    const api = crearApiFalsa({
      'POST /api/ventas': () =>
        json({ ventaId: 1, numeroVenta: 'VEN-1', estado: 'Pendiente', esReintento: false }, 202, { Location: '/api/ventas/1' }),
    });
    const { http } = cliente(api.fetch);

    const r = await solicitarVenta(http, { claveOperacion: 'k', clienteId: 7, metodoPago: 'Efectivo', lineas: [] });

    expect(r).toMatchObject({ ventaId: 1, estado: 'Pendiente', esReintento: false });
  });

  it('200 se trata como reintento aunque el cuerpo no lo diga', async () => {
    const api = crearApiFalsa({ 'POST /api/ventas': () => json({ ventaId: 1, estado: 'Pendiente', esReintento: false }, 200) });
    const { http } = cliente(api.fetch);

    const r = await solicitarVenta(http, { claveOperacion: 'k', clienteId: 7, metodoPago: 'Efectivo', lineas: [] });

    expect(r.esReintento).toBe(true);
  });

  it('autorizar envía el total que vio quien autoriza; rechazar envía el motivo', async () => {
    const api = crearApiFalsa({
      'POST /api/ventas/5/autorizar': () => json({ ventaId: 5, facturaId: 42 }),
      'POST /api/ventas/6/rechazar': () => json({ id: 6, estado: 'Rechazada' }),
    });
    const { http } = cliente(api.fetch);

    expect((await autorizarVenta(http, 5, 1180)).facturaId).toBe(42);
    expect((await rechazarVenta(http, 6, 'Cliente sin documentos')).estado).toBe('Rechazada');
    expect(api.solicitudes.map((s) => s.cuerpo)).toEqual([{ totalConfirmado: 1180 }, { motivo: 'Cliente sin documentos' }]);
  });

  it('un 403 por la regla de los cuatro ojos se explica en lenguaje de negocio', async () => {
    const api = crearApiFalsa({
      'POST /api/ventas/5/autorizar': () =>
        problema(403, { title: 'Prohibido', codigo: 'AutorizacionNoPermitida', detail: 'No puede autorizar su propia venta.' }),
    });
    const { http } = cliente(api.fetch);

    const error = (await autorizarVenta(http, 5, 1).catch((e: unknown) => e)) as ApiError;

    expect(error).toBeInstanceOf(ApiError);
    expect(error.explicacion).toBe(explicarRechazo('AutorizacionNoPermitida'));
    expect(error.detalle).toBe('No puede autorizar su propia venta.');
  });
});
