# NovaTech SPA: cliente web de ventas y facturación

Este es el cliente consumidor de la API REST de NovaTech (Parte 3, ISO-720). Es una aplicación de una sola
página en **React 18 + Vite + TypeScript + React Router**, con CSS propio y sin frameworks de UI. Entra con el
login único de la Web de NovaTech (código de un solo uso + PKCE, canjeado por un JWT), consulta el catálogo (solo Disponible/Agotado, nunca cantidades), arma una venta y la envía a autorización; un supervisor la autoriza (se emite la factura electrónica e-CF) o la rechaza con motivo, y la SPA muestra la factura,
con su e-NCF, su estado ante la DGII y la descarga del PDF.

## Requisitos

- Node.js 20, 22 o 24 (lo exige Vitest 4) y npm 10 o posterior.
- La API de NovaTech corriendo en HTTPS (perfil `https` de `NovaTech.Web`, `https://localhost:7180`).

## Ejecución con NovaTech

Al arrancar `NovaTech.Web` con el perfil `https`, el cliente compilado se sirve en `/punto-de-venta/` y usa la
API del mismo sitio. Solo la compilación desde fuente necesita Node.js y npm. La publicación de .NET incluye el cliente.

## Desarrollo independiente

Para usar Vite con recarga en caliente, inicia NovaTech.Web con la variable de entorno
`Spa__Url=https://localhost:5173/` y después ejecuta Vite. Así el login único devuelve el código al origen de Vite.

### Instalación

`C:\claude` tiene un `package.json` en un nivel superior. Por eso npm se ejecuta **siempre dentro de esta carpeta**:

```powershell
cd clients/novatech-spa
npm install
# o, desde la raíz del repositorio:
npm install --prefix clients/novatech-spa
```

### Configuración

Copie `.env.example` como `.env.local` y ajuste la variable:

| Variable | Por defecto | Uso |
|---|---|---|
| `VITE_API_URL` | `https://localhost:7180` | URL base de la API. Tiene que ser HTTPS: la API responde 400 a `/api` por HTTP para que el token no viaje en claro. |

La variable se fija al compilar (Vite la incrusta en el paquete). Si la cambia, reinicie `npm run dev` o vuelva a compilar.

Del lado de la API, el origen `https://localhost:5173` tiene que estar en `Cors:OrigenesPermitidos`, que ya es el valor
por defecto del contrato.

### Ejecución de Vite

Desde la carpeta del cliente:

```powershell
npm run dev        # https://localhost:5173
```

El servidor de desarrollo corre **siempre en HTTPS y en el puerto 5173** (`strictPort`). Si el puerto está ocupado
falla en lugar de buscar otro, porque CORS solo permite ese origen exacto. Hay dos maneras de obtener el certificado:

1. **Certificado autofirmado (por defecto).** `@vitejs/plugin-basic-ssl` genera uno al arrancar. La primera vez el
   navegador muestra "La conexión no es privada": elija *Configuración avanzada → Continuar a localhost*.
   Haga lo mismo una vez con `https://localhost:7180/swagger` si el certificado de la API tampoco es de confianza.
   Si no lo acepta, `fetch` falla y la SPA muestra "No se pudo conectar con la API…".
2. **Certificado de desarrollo de .NET (sin advertencias).** Si `certs/localhost.pem` y `certs/localhost.key` existen,
   Vite los usa en lugar del autofirmado:

   ```powershell
   dotnet dev-certs https --trust
   dotnet dev-certs https --export-path ./certs/localhost.pem --format Pem --no-password
   ```

   La carpeta `certs/` está en `.gitignore`: los certificados nunca se versionan.

Para la demo completa levante primero la API (`dotnet run --project src/NovaTech.Web --launch-profile https`) y luego la SPA.

## Pruebas y compilación

```powershell
npm test           # Vitest + Testing Library (jsdom), una pasada
npm run test:e2e  # Edge real: login único, catálogo y ancho móvil; Web y API interceptadas, sin credenciales
npm run test:watch # modo observación
npm run typecheck  # tsc estricto sobre el código y las pruebas
npm run build      # typecheck + paquete de producción en dist/
npm run preview    # sirve dist/ en https://localhost:5173
```

Las pruebas **no necesitan la API**: Vitest simula `fetch` con respuestas que siguen el contrato JSON
(`src/test/apiFalsa.tsx`). Playwright inicia Vite, usa Edge instalado e intercepta las rutas de la API;
simula el `302` de la Web con el código, comprueba el canje, el catálogo y que la página móvil no tenga
desplazamiento horizontal.
Para ejecutar todas las suites de .NET y SPA desde la raíz: `./scripts/probar-todo.ps1 -ConRabbitMq`.
Esta opción inicia RabbitMQ y exige que Web y Worker estén detenidos porque las pruebas recrean colas.
Cubren:

| Archivo | Qué verifica |
|---|---|
| `src/api/cliente.test.ts` | El encabezado `Authorization: Bearer`, que el canje del código sea anónimo, que un 401 cierre la sesión (y un 403 no), que un 422 `problem+json` se traduzca a un mensaje de negocio con su `detail`, `codigo` y `traceId`, los errores de validación 400, las respuestas que no son JSON, el error de red frente al error HTTP, la descarga del PDF como blob y la diferencia entre 201 y 200 (reintento). |
| `src/ventas/carrito.test.ts` | El carrito (agregar, sumar, acotar al máximo por línea, quitar, vaciar) y los totales, que replican `CalculoVenta` del servidor: descuento antes del ITBIS, redondeo `AwayFromZero` a 2 decimales, ITBIS sobre el subtotal y no por línea, y cálculo en centavos sin errores de coma flotante. |
| `src/ventas/intentoVenta.test.ts` | La `claveOperacion`: se genera una vez por intento, se **reutiliza** en el reintento después de un error de red y cambia después de un rechazo 4xx o de un éxito. |
| `src/facturas/cobro.test.ts` | La situación de cobro (al día, vence hoy, vencida y su tramo de antigüedad), el cuadre total − cobros − notas de crédito = saldo, el nombre del PDF, que solo se enlacen URLs `https` y el formato `RD$1,234.56`. |
| `src/App.test.tsx` | Los flujos completos con las rutas reales: el login único (redirige a la Web con `state` y desafío PKCE, canjea el código con el verificador correcto y vuelve a la pantalla pedida; rechaza un `state` ajeno; explica un código vencido), el cierre de sesión hacia la Web sin volver a iniciarla, la ruta protegida ("Acceso restringido" sin el permiso), el 401 a mitad de la sesión, el catálogo y su estado vacío, una venta con error de red y reintento con **la misma clave**, un 422 de existencia, una venta a crédito que queda pendiente de autorización, la cola del supervisor (autorizar y llegar a la factura, rechazar con motivo, 403 de los cuatro ojos), el detalle de la factura con su e-NCF y su estado DGII, la descarga del PDF con Bearer y la factura ajena o inexistente (404). |

## Endpoints que consume

Todos siguen la sección 2.2 del contrato (`docs/superpowers/specs/2026-11-21-parte3-design.md`). JSON en camelCase,
enums como string y errores en `application/problem+json`.

| Pantalla | Método y ruta | Permiso que exige la API |
|---|---|---|
| Login único (`/sso`) | `POST /api/auth/intercambio` `{codigo, verificador}` | anónimo (10 canjes por minuto, luego 429) |
| Catálogo | `GET /api/productos?q=&categoriaId=&estado=&existencia=&pagina=&tamanoPagina=` (y `GET /api/categorias` para el filtro de categoría) | `Productos.Ver` (`Categorias.Ver` para el filtro de categoría) |
| Detalle de producto | `GET /api/productos/{id}` | `Productos.Ver` |
| Nueva venta: buscador de clientes | `GET /api/clientes?q=&pagina=` | `Clientes.Ver` |
| Nueva venta: emitir | `POST /api/ventas` | `Ventas.Crear` y `Facturacion.Emitir` |
| Factura | `GET /api/facturas/{id}` | `Facturacion.Ver` (un vendedor solo ve las suyas) |
| Factura: PDF | `GET /api/facturas/{id}/pdf` | `Facturacion.Ver` |

El menú y las rutas se ocultan o se bloquean según los `permisos` que devuelve el login. Es solo una ayuda visual:
quien decide es la API, que vuelve a validar cada permiso.

## Decisiones de diseño

- **Un solo login, el de la Web.** La SPA no pide contraseña. `auth/inicioSesionUnico.ts` genera `state` y verificador
  PKCE, abre `/Account/AutorizarSpa` y, al volver a `/sso#codigo=…&state=…`, comprueba el `state` y canjea el código.
  En `sessionStorage` solo queda, durante el ida y vuelta, el `state`, el verificador y la ruta de destino; nunca el
  token. **Cerrar sesión** abre la confirmación de la Web, que cierra las dos aplicaciones.
- **El token vive solo en memoria** (contexto de React), nunca en `localStorage` ni en `sessionStorage`, donde un script
  inyectado podría leerlo. Al recargar la página se repite el login único, que no pide la contraseña mientras la sesión
  de la Web siga abierta. La sesión se cierra sola al vencer el token y también ante cualquier 401 de la API (token alterado,
  vencido o usuario desactivado).
- **No se envían cookies** (`credentials: 'omit'`): la API solo acepta Bearer, así que la SPA y el MVC no se mezclan.
- **Idempotencia de la venta.** `claveOperacion` se genera con `crypto.randomUUID()` una sola vez por intento.
  - Si no hay respuesta (error de red, tiempo agotado o 5xx), el resultado es *incierto*: el carrito se bloquea y
    "Reintentar envío" manda **la misma clave**. Si la venta ya se había registrado, la API responde 200 con
    `esReintento=true` y la pantalla muestra la factura original, sin duplicarla.
  - Un 4xx es un rechazo definitivo: nada se registró, así que se puede corregir el carrito y reenviar. El reenvío
    es un intento nuevo y lleva **otra** clave, porque reusar una clave con un contenido distinto sería ambiguo para
    el servidor.
  - Además, el botón se deshabilita mientras se envía, para que un doble clic no dispare dos solicitudes.
- **Totales de referencia.** El carrito calcula el subtotal, el ITBIS del 18 % y el total con las mismas reglas de
  redondeo que el servidor, pero la pantalla aclara que **el total oficial lo calcula el servidor** con el precio y la
  tasa vigentes. La factura muestra siempre los montos que devuelve la API.
- **Errores.** Cada rechazo 422 (`codigo` = `MotivoRechazoVenta`) tiene una explicación de negocio que dice qué hacer
  (`src/api/errores.ts`). La explicación también se elige por `codigo` en el 409 (`Concurrencia`), el 503
  (`SecuenciaAgotada`: se agotó el rango de e-NCF) y el 500 (`ErrorEmision`), que son los códigos HTTP que
  usa `MapeoErroresApi` de la API. Debajo aparece el `detail` concreto del servidor y el `traceId` para soporte.
  Un 404 de factura se muestra como "no encontrada o sin acceso", igual que hace la API con las facturas ajenas.
- **Factura.** Además del detalle y los totales, muestra la situación de cobro (al día, vence hoy o vencida, con su
  tramo de antigüedad), los pagos (fecha, método, referencia y monto), las notas de crédito y un aviso si total − cobros −
  notas de crédito no cuadra con el saldo pendiente que informa el servidor. Tiene una vista de impresión limpia,
  y el PDF se descarga con `fetch` + Bearer + `Blob`, porque un enlace directo no llevaría el token.
- **Accesibilidad.** Todos los campos tienen etiqueta, los avisos de error usan `role="alert"` y reciben el foco,
  hay un enlace "Saltar al contenido", las tablas tienen `caption` y `scope` y el foco se ve en todos los controles.
  El diseño se adapta a pantallas angostas.
- **Formato.** Los montos se muestran como `RD$1,234.56` (es-DO) y las fechas como `dd/mm/aaaa`.

## Estructura

```
src/
  api/          cliente HTTP (Bearer, problem+json, 401), endpoints del contrato, tipos y errores
  auth/         contexto de sesión en memoria, login único con PKCE y ruta protegida
  componentes/  cabecera y layout, avisos, estados de carga y vacío, insignias, paginación, campo numérico
  facturas/     situación de cobro, cuadre y descarga del PDF
  paginas/      Login (redirección a la Web), Sso (canje del código), Catálogo, ProductoDetalle, NuevaVenta, Facturas, Factura
  ventas/       carrito (lógica pura + contexto) e intento de venta (claveOperacion)
  test/         configuración de Vitest y API falsa
```

## Limitaciones conocidas

- La API de la Parte 3 no tiene un listado de facturas. La pantalla *Facturas* muestra las emitidas en la sesión y
  permite abrir una por su identificador; el listado completo sigue en el módulo de Facturación del sistema web.
- El cliente se programó contra el contrato antes de que existiera la API. Si la API final nombra distinto los campos
  de `pagos[]` o `notasCredito[]` (el contrato no los detalla), hay que ajustar `PagoApi` y `NotaCreditoApi` en
  `src/api/tipos.ts`. Esos tipos ya aceptan las variantes más probables (`fecha`/`fechaPago`, `monto`/`total`).
