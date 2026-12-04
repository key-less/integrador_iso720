import { expect, test, type Page } from '@playwright/test';

const producto = {
  id: 1,
  sku: 'LAP-001',
  nombre: 'Laptop Pro 14',
  descripcion: 'Laptop de 14 pulgadas',
  categoria: 'Computadoras',
  precio: 1000,
  disponible: true,
  activo: true,
};

/**
 * Web de NovaTech simulada: con la sesión ya abierta, `/Account/AutorizarSpa` devuelve a la SPA con un código
 * para el `state` recibido (el mismo 302 que emite la Web real).
 */
async function prepararWeb(page: Page) {
  await page.route('https://localhost:7180/Account/AutorizarSpa?**', async (route) => {
    const url = new URL(route.request().url());
    expect(url.searchParams.get('desafio')).toMatch(/^[A-Za-z0-9_-]{43}$/);
    await route.fulfill({
      status: 302,
      headers: { Location: `https://localhost:5173/sso#codigo=codigo-de-prueba&state=${url.searchParams.get('state')}` },
    });
  });
}

async function prepararApi(page: Page) {
  await prepararWeb(page);
  await page.route('https://localhost:7180/api/**', async (route) => {
    const request = route.request();
    const url = new URL(request.url());
    const headers = {
      'Access-Control-Allow-Origin': 'https://localhost:5173',
      'Access-Control-Allow-Headers': 'Authorization, Content-Type',
      'Access-Control-Allow-Methods': 'GET, POST, OPTIONS',
    };

    if (request.method() === 'OPTIONS') {
      await route.fulfill({ status: 204, headers });
      return;
    }

    if (url.pathname === '/api/auth/intercambio' && request.method() === 'POST') {
      expect(request.postDataJSON()).toMatchObject({ codigo: 'codigo-de-prueba' });
      await route.fulfill({
        status: 200,
        headers,
        json: {
          accessToken: 'token-de-prueba',
          tokenType: 'Bearer',
          expiraEn: 1800,
          usuario: {
            id: 3,
            nombre: 'Vera Vendedora',
            email: 'vendedor@test.com',
            rol: 'Vendedor',
            permisos: ['Productos.Ver', 'Clientes.Ver', 'Ventas.Crear', 'Ventas.VerPropias', 'Facturacion.Ver'],
          },
        },
      });
      return;
    }

    if (url.pathname === '/api/productos' && request.method() === 'GET') {
      expect(request.headers().authorization).toBe('Bearer token-de-prueba');
      await route.fulfill({
        status: 200,
        headers,
        json: { items: [producto], pagina: 1, tamanoPagina: 20, totalPaginas: 1, totalRegistros: 1 },
      });
      return;
    }

    await route.fulfill({ status: 404, headers, json: { title: 'No encontrado' } });
  });
}

test('login único y catálogo funcionan en un navegador real', async ({ page }) => {
  await prepararApi(page);
  await page.goto('/catalogo');

  await expect(page.getByRole('heading', { name: 'Catálogo de productos' })).toBeVisible();
  await expect(page.getByRole('link', { name: 'Laptop Pro 14' })).toBeVisible();
  await expect(page).toHaveURL(/\/catalogo$/);
  await expect(page.getByRole('row', { name: /Laptop Pro 14/ }).getByText('Disponible')).toBeVisible();
  await expect(page.getByRole('columnheader', { name: 'Existencia' })).toHaveCount(0);
  await page.getByRole('button', { name: 'Agregar Laptop Pro 14 al carrito' }).click();
  await expect(page.getByRole('link', { name: 'Nueva venta 1 artículo en el carrito' })).toBeVisible();
});

test('tras el login único, el catálogo cabe en una pantalla móvil', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await prepararApi(page);
  await page.goto('/catalogo');
  await expect(page.getByRole('heading', { name: 'Catálogo de productos' })).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(390);
});
