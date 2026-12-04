import { screen, waitFor, within } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import type { ClienteSolicitud, ProductoSolicitud } from '../api/tipos';
import { CLIENTE, PRODUCTO, crearApiFalsa, iniciarSesion, json, problema, renderizarApp, tokenDe } from '../test/apiFalsa';

const PERMISOS_SUPERVISOR = [
  'Productos.Ver',
  'Productos.Crear',
  'Categorias.Ver',
  'Clientes.Ver',
  'Clientes.Crear',
  'Ventas.Crear',
  'Facturacion.Emitir',
  'Facturacion.Ver',
];

const paginado = <T,>(items: T[]) => ({ items, pagina: 1, tamanoPagina: 20, totalPaginas: 1, totalRegistros: items.length });

function base(permisos = PERMISOS_SUPERVISOR) {
  return {
    'POST /api/auth/intercambio': () => json(tokenDe(permisos, 'Supervisor')),
    'GET /api/productos': () => json(paginado([PRODUCTO])),
    'GET /api/categorias': () => json([{ id: 3, nombre: 'Componentes' }, { id: 4, nombre: 'Redes' }]),
  };
}

describe('alta de clientes', () => {
  it('registra el cliente, envía el contrato de la API y deja el formulario listo para otro', async () => {
    const api = crearApiFalsa({
      ...base(),
      'POST /api/clientes': (s) => json({ ...CLIENTE, id: 15, nombre: (s.cuerpo as ClienteSolicitud).nombre }, 201, { Location: '/api/clientes/15' }),
    });
    const { usuario } = renderizarApp('/clientes/nuevo', api.fetch);
    await iniciarSesion(usuario, screen);

    await usuario.selectOptions(await screen.findByLabelText('Tipo de documento'), 'RNC');
    await usuario.type(screen.getByLabelText('Número de documento'), '131246753');
    await usuario.type(screen.getByLabelText('Nombre'), 'Distribuidora Caribe');
    await usuario.type(screen.getByLabelText('Email'), 'compras@caribe.com.do');
    await usuario.type(screen.getByLabelText('Teléfono'), '809-555-0110');
    await usuario.clear(screen.getByLabelText('Límite de crédito (RD$)'));
    await usuario.type(screen.getByLabelText('Límite de crédito (RD$)'), '25000');
    await usuario.click(screen.getByRole('button', { name: 'Registrar cliente' }));

    expect(await screen.findByText('Cliente «Distribuidora Caribe» registrado.')).toBeInTheDocument();
    const enviado = api.solicitudes.find((s) => s.metodo === 'POST' && s.ruta === '/api/clientes');
    expect(enviado?.cuerpo).toEqual({
      tipoDocumento: 'RNC',
      numeroDocumento: '131246753',
      nombre: 'Distribuidora Caribe',
      email: 'compras@caribe.com.do',
      telefono: '809-555-0110',
      limiteCredito: 25000,
    });
    expect(enviado?.encabezados.get('Authorization')).toBe('Bearer token-de-prueba');
    expect(screen.getByLabelText('Nombre')).toHaveValue('');
    expect(screen.getByRole('link', { name: 'Ir a nueva venta' })).toHaveAttribute('href', '/ventas/nueva');
  });

  it('no envía nada si faltan datos y marca cada campo', async () => {
    const api = crearApiFalsa(base());
    const { usuario } = renderizarApp('/clientes/nuevo', api.fetch);
    await iniciarSesion(usuario, screen);

    await usuario.click(await screen.findByRole('button', { name: 'Registrar cliente' }));

    expect(screen.getByLabelText('Tipo de documento')).toHaveAttribute('aria-invalid', 'true');
    expect(screen.getByLabelText('Email')).toHaveAccessibleDescription('El email es obligatorio.');
    expect(screen.getByLabelText('Tipo de documento')).toHaveFocus();
    expect(api.solicitudes.some((s) => s.ruta === '/api/clientes')).toBe(false);
  });

  it('un 409 explica que el cliente ya existe y conserva lo escrito', async () => {
    const api = crearApiFalsa({
      ...base(),
      'POST /api/clientes': () => problema(409, { title: 'Conflicto', detail: 'Ya existe un cliente con este email.', codigo: 'Duplicado' }),
    });
    const { usuario } = renderizarApp('/clientes/nuevo', api.fetch);
    await iniciarSesion(usuario, screen);

    await usuario.selectOptions(await screen.findByLabelText('Tipo de documento'), 'Pasaporte');
    await usuario.type(screen.getByLabelText('Número de documento'), 'PX123');
    await usuario.type(screen.getByLabelText('Nombre'), 'Ana Pérez');
    await usuario.type(screen.getByLabelText('Email'), 'ana@correo.com');
    await usuario.type(screen.getByLabelText('Teléfono'), '809-555-0111');
    await usuario.click(screen.getByRole('button', { name: 'Registrar cliente' }));

    const alerta = await screen.findByRole('alert');
    expect(alerta).toHaveTextContent('Ya existe un registro con esos datos.');
    expect(alerta).toHaveTextContent('Ya existe un cliente con este email.');
    expect(screen.getByLabelText('Nombre')).toHaveValue('Ana Pérez');
  });

  it('los errores 400 de la API se muestran junto a su campo', async () => {
    const api = crearApiFalsa({
      ...base(),
      'POST /api/clientes': () =>
        problema(400, { title: 'Validación', errors: { NumeroDocumento: ['El RNC debe tener 9 dígitos y un dígito verificador válido'] } }),
    });
    const { usuario } = renderizarApp('/clientes/nuevo', api.fetch);
    await iniciarSesion(usuario, screen);

    await usuario.selectOptions(await screen.findByLabelText('Tipo de documento'), 'RNC');
    await usuario.type(screen.getByLabelText('Número de documento'), '123456789');
    await usuario.type(screen.getByLabelText('Nombre'), 'Empresa');
    await usuario.type(screen.getByLabelText('Email'), 'e@empresa.com');
    await usuario.type(screen.getByLabelText('Teléfono'), '809-555-0112');
    await usuario.click(screen.getByRole('button', { name: 'Registrar cliente' }));

    expect(await screen.findByRole('alert')).toHaveTextContent('Revise los campos marcados.');
    expect(screen.getByLabelText('Número de documento')).toHaveAccessibleDescription(
      expect.stringContaining('dígito verificador válido'),
    );
  });

  it('sin el permiso Clientes.Crear no aparece en el menú y la ruta muestra "Acceso restringido"', async () => {
    const api = crearApiFalsa(base(['Productos.Ver', 'Facturacion.Ver']));
    const { usuario } = renderizarApp('/clientes/nuevo', api.fetch);
    await iniciarSesion(usuario, screen);

    expect(await screen.findByRole('heading', { name: 'Acceso restringido' })).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Nuevo cliente' })).not.toBeInTheDocument();
  });
});

describe('alta de productos', () => {
  async function llenarProducto(usuario: Parameters<typeof iniciarSesion>[0], precio: string, costo: string) {
    await usuario.selectOptions(await screen.findByLabelText('Categoría'), 'Componentes');
    await usuario.type(screen.getByLabelText('SKU'), 'ram-ddr5-32');
    await usuario.type(screen.getByLabelText('Nombre'), 'Memoria RAM DDR5 32 GB');
    await usuario.type(screen.getByLabelText('Precio de venta (RD$)'), precio);
    await usuario.type(screen.getByLabelText('Costo unitario (RD$)'), costo);
  }

  it('desde el catálogo abre el formulario, registra el producto y enlaza a su ficha', async () => {
    const api = crearApiFalsa({
      ...base(),
      'POST /api/productos': (s) => {
        const p = s.cuerpo as ProductoSolicitud;
        return json({ ...PRODUCTO, id: 21, sku: p.sku, nombre: p.nombre, categoria: 'Componentes', precio: p.precio, disponible: false }, 201);
      },
    });
    const { usuario } = renderizarApp('/catalogo', api.fetch);
    await iniciarSesion(usuario, screen);

    await usuario.click(await screen.findByRole('link', { name: 'Nuevo producto' }));
    await llenarProducto(usuario, '8500', '6200');
    expect(screen.getByText('Margen por unidad: RD$2,300.00.')).toBeInTheDocument();
    await usuario.click(screen.getByRole('button', { name: 'Registrar producto' }));

    expect(await screen.findByText('Producto «Memoria RAM DDR5 32 GB» registrado.')).toBeInTheDocument();
    expect(api.solicitudes.find((s) => s.metodo === 'POST' && s.ruta === '/api/productos')?.cuerpo).toEqual({
      categoriaId: 3,
      sku: 'RAM-DDR5-32',
      nombre: 'Memoria RAM DDR5 32 GB',
      precio: 8500,
      costo: 6200,
      stockMinimo: 5,
    });
    expect(screen.getByRole('link', { name: 'Ver producto' })).toHaveAttribute('href', '/productos/21');
    // La categoría se conserva para registrar el siguiente producto de la misma.
    expect(screen.getByLabelText('Categoría')).toHaveValue('3');
    expect(screen.getByLabelText('SKU')).toHaveValue('');
  });

  it('no deja enviar un precio menor que el costo', async () => {
    const api = crearApiFalsa(base());
    const { usuario } = renderizarApp('/productos/nuevo', api.fetch);
    await iniciarSesion(usuario, screen);

    await llenarProducto(usuario, '100', '200');
    await usuario.click(screen.getByRole('button', { name: 'Registrar producto' }));

    expect(screen.getByLabelText('Precio de venta (RD$)')).toHaveAccessibleDescription(
      expect.stringContaining('no puede ser menor que el costo'),
    );
    expect(api.solicitudes.some((s) => s.ruta === '/api/productos' && s.metodo === 'POST')).toBe(false);
  });

  it('un 422 CategoriaNoDisponible marca la categoría y vuelve a cargar la lista', async () => {
    let cargasCategorias = 0;
    const api = crearApiFalsa({
      ...base(),
      'GET /api/categorias': () => {
        cargasCategorias += 1;
        return json([{ id: 3, nombre: 'Componentes' }]);
      },
      'POST /api/productos': () =>
        problema(422, { title: 'Regla de negocio', detail: 'La categoría no existe o está inactiva.', codigo: 'CategoriaNoDisponible' }),
    });
    const { usuario } = renderizarApp('/productos/nuevo', api.fetch);
    await iniciarSesion(usuario, screen);

    await llenarProducto(usuario, '900', '500');
    await usuario.click(screen.getByRole('button', { name: 'Registrar producto' }));

    expect(await screen.findByRole('alert')).toHaveTextContent('La categoría elegida ya no está disponible.');
    expect(screen.getByLabelText('Categoría')).toHaveAttribute('aria-invalid', 'true');
    await waitFor(() => expect(cargasCategorias).toBe(2));
  });

  it('sin categorías activas explica qué hacer en lugar de mostrar el formulario', async () => {
    const api = crearApiFalsa({ ...base(), 'GET /api/categorias': () => json([]) });
    const { usuario } = renderizarApp('/productos/nuevo', api.fetch);
    await iniciarSesion(usuario, screen);

    expect(await screen.findByText('No hay categorías activas.')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Registrar producto' })).not.toBeInTheDocument();
  });

  it('un vendedor (sin Productos.Crear) no ve el botón en el catálogo', async () => {
    const api = crearApiFalsa(base(['Productos.Ver', 'Categorias.Ver', 'Clientes.Ver', 'Clientes.Crear']));
    const { usuario } = renderizarApp('/catalogo', api.fetch);
    await iniciarSesion(usuario, screen);

    const encabezado = (await screen.findByRole('heading', { name: 'Catálogo de productos' })).closest('header')!;
    expect(within(encabezado).queryByRole('link', { name: 'Nuevo producto' })).not.toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Nuevo cliente' })).toBeInTheDocument();
  });
});
