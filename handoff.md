# Project Handoff — NovaTech (ISO720 Integrador)

## Estado actual — 2026-12-03 (cuadre de caja con aprobación e integración de los PR #6 y #8)

### Estado actual del proyecto

- **Cuadre de caja:** por decisión del cliente, la venta de contado se cuenta en la caja de quien la vendió, no de quien la autorizó. El cajero envía su cuadre del día (efectivo, vouchers y transferencias contados) desde **Facturación → Cuadre de caja**. Un Supervisor o un Administrador distinto lo aprueba o lo rechaza con motivo en **Cuadres por aprobar**. Permisos nuevos `Caja.Cuadrar` y `Caja.AprobarCuadre`, entidad `CierreCaja`, migración `V34_CierresCaja` y `docs/script.sql` regenerado. Diseño en `docs/10` («Cuadre de caja con aprobación»).
- **PR integrados en esta rama:** #8 (arranque del Punto de venta en `/punto-de-venta/`) y #6 (filtros de estado y existencia del catálogo). #6 se adaptó para no revelar existencias: `existencia=BajoMinimo` exige `Inventario.Ver` (TC254) y la SPA ofrece solo Todas, Disponibles y Agotados. Los borradores #5 y #7 quedaron sobre esta rama para que no choquen.
- Verificación: .NET **895/903 en net8.0 y en net10.0** (8 omitidas por RabbitMQ); SPA Vitest **99/99** y Playwright **2/2**; Newman **47 solicitudes, 67 aserciones, 0 fallidas** contra la Web en LocalDB, con V34 aplicada al arrancar. Pruebas nuevas TC254–TC262.

### En qué falló

- No se revisaron los PR abiertos antes de empezar la autorización de ventas, aunque el usuario lo pidió. #6 chocaba en `Catalogo.tsx`, `App.test.tsx`, `docs/11` y `handoff.md`, y en el fondo con el filtro «Bajo mínimo». Se resolvió integrándolos después.
- Dos scripts de edición de documentos fallaron por escapes `\N` en rutas de Windows dentro de cadenas de Python; un commit de merge salió sin la documentación y se completó con `--amend` antes de subirlo.
- Las pruebas HTTP comparan HTML: Razor codifica los acentos (`aprobaci&#xF3;n`), así que la aserción se hace sobre `WebUtility.HtmlDecode`.

### En qué podemos mejorar

- Antes de tocar archivos compartidos, listar los PR abiertos y sus archivos (`gh pr list` y `gh pr view --json files`) y decidir el orden de integración.
- Las notas de crédito no guardan el método de devolución: el cuadre resta las devoluciones del neto, no de un método en particular.
- El cuadre con aprobación solo existe en la Web; la SPA y la API no lo exponen.

### Qué hicimos para resolverlo

- TDD: TC255–TC262 antes del servicio y de las pantallas; TC168, TC170, TC207 y TC154 se actualizaron al nuevo contrato.
- Merge de #8 y #6 con conflictos resueltos a mano, TC239 adaptada (el vendedor ya no recibe `stock`) y TC240 con el Supervisor.

## Estado actual — 2026-12-03 (autorización de ventas y existencias ocultas en el punto de venta)

### Estado actual del proyecto

- **Pedido urgente del cliente:** el punto de venta no muestra cuánta mercancía hay, y ninguna venta descarga inventario sin autorización. Se investigaron opciones (POS con aprobación de gerente, cola de aprobación tipo ERP, umbrales) y el usuario eligió la **opción A: toda venta queda pendiente y otra persona con `Ventas.Autorizar` la autoriza o la rechaza**, en la Web y en la SPA, sin excepción para Supervisor ni Administrador.
- Dominio: permiso `Ventas.Autorizar` (Supervisor y Administrador); estado `Rechazada`; `Venta.RevisadaPorId`, `FechaRevision`, `MotivoRechazo` (migración `V33_AutorizacionVentas`, `docs/script.sql` regenerado). El Vendedor pierde `Facturacion.Emitir`, `Inventario.Ver` y `Reporte.Inventario`.
- Reglas en servicios (`PoliticaAutorizacion`, `EmisionService`, `VentaService`): autorizar = emitir; regla de los cuatro ojos; rechazo con motivo 5–500 y UPDATE condicional; solo quien vendió edita o borra su venta pendiente; el aviso de existencia insuficiente no revela la cantidad a quien no tiene `Inventario.Ver`.
- API: `POST /api/ventas` → 202 pendiente; `GET /api/ventas`, `GET /api/ventas/{id}`, `POST /api/ventas/{id}/autorizar`, `POST /api/ventas/{id}/rechazar`; `ProductoApi.disponible` y `stock`/`stockMinimo` omitidos sin `Inventario.Ver`. `docs/api/openapi.json` regenerado.
- Web: vista previa con «Autorizar y emitir factura» y «Rechazar» (motivo) para quien revisa; el vendedor ve «Espera la autorización de un supervisor». Catálogo, detalle de producto, formulario de venta e inicio sin cantidades para el Vendedor.
- SPA: catálogo y detalle solo con Disponible/Agotado; «Nueva venta» → «Enviar a autorización» → detalle de la venta; páginas nuevas `Ventas.tsx` («Mis ventas» / «Por autorizar») y `VentaDetalle.tsx` (autorizar → factura; rechazar con motivo).
- Verificación: .NET **874/882 en net8.0 y en net10.0** (8 omitidas por RabbitMQ); SPA typecheck y build OK, **Vitest 97/97**, **Playwright 2/2**; **Newman 47 solicitudes, 67 aserciones, 0 fallidas** contra la Web real en LocalDB (`docs/evidencias/130_newman_autorizacion_ventas.txt`). Pruebas nuevas TC241–TC253 en `docs/11`; diseño en `docs/10` (sección «Autorización de ventas y existencias ocultas»).

### En qué falló

- Varias pruebas antiguas asumían que el mismo usuario crea y emite la venta, o que el Vendedor ve inventario. Se adaptaron: `EscenarioFacturacion` tiene un `Autorizador` distinto del `Actor`, y los helpers HTTP autorizan con otro usuario.
- El evento `VentaRealizada` tomaba el usuario actual (ahora el autorizador). Se fijó al vendedor (`venta.UsuarioId`).
- Se detectó un hueco de los cuatro ojos: un Supervisor podía editar la prefactura de otro y luego autorizarla. Se cerró con `PrefacturasPropias()` (TC245).
- Newman: el límite de 5 logins por minuto por IP no admitía el token del supervisor además de los otros cinco; se quitó el login de almacén (su 403 lo cubre «Vendedor no autoriza (403)»). Corridas seguidas dan 429 en cascada: hay que esperar un minuto entre corridas.
- Prettier sin configuración volvió a reformatear toda la SPA; se restauró desde HEAD y se reaplicaron solo los cambios.

### En qué podemos mejorar

- Cuadre de caja: resuelto en la entrada siguiente (caja del vendedor y aprobación de un Supervisor o Administrador).
- Los PR #8 (arranque del Punto de venta) y #6 (filtros del catálogo) se integraron en esta rama. Para que #6 no revele existencias: `existencia=BajoMinimo` exige `Inventario.Ver` (TC254, 403 al Vendedor) y la SPA solo ofrece Todas/Disponibles/Agotados.
- Sin notificación al supervisor cuando entra una venta pendiente (la cola se consulta a demanda); se podría publicar un evento `VentaPendiente` por el outbox.
- El repositorio no pasa `dotnet format --verify-no-changes` (saltos de línea y estilo previos); conviene normalizarlo en un commit aparte, igual que fijar la configuración de Prettier de la SPA.

### Qué hicimos para resolverlo

- TDD: pruebas nuevas de servicio, API, Web y SPA antes de cada pieza; luego se adaptaron las pruebas antiguas al flujo de dos personas.
- `docs/script.sql`, OpenAPI, colección y environment de Postman, `README` de la SPA, `docs/10`, `docs/11` e `INSTRUCCIONES_APERTURA.md` actualizados.

## Estado actual — 2026-12-03 (arranque automático del Punto de venta)

### Estado actual del proyecto

- Abrir `NovaTech.sln`, iniciar `NovaTech.Web` con el perfil `https` y entrar por **Punto de venta** en el menú de Gestión. La Web sirve el cliente en `/punto-de-venta/` con el mismo acceso y certificado HTTPS.
- La compilación desde el código fuente requiere Node.js y npm. MSBuild restaura el lockfile al faltar las dependencias o cambiar la versión fijada, y agrega el cliente a la salida de build y publish. La aplicación publicada ya contiene el cliente compilado.

### En qué falló

- El enlace anterior apuntaba a un proceso Vite en el puerto 5173. Al iniciar solo la Web, el navegador recibía conexión rechazada. El primer arreglo requería una segunda consola y no cubría el arranque normal desde Visual Studio.
- La primera prueba de empaquetado mezcló elementos de contenido del proyecto con los de Vite y falló en publicación. El target final registra exclusivamente los archivos generados por Vite.

### En qué podemos mejorar

- Cuando se trabaje en la interfaz con recarga en caliente, el modo independiente se puede activar con `Spa__Url`. El README del cliente explica la configuración.

### Qué hicimos para resolverlo

- React Router y Vite usan la misma ruta base. El login único regresa al callback integrado y la SPA conserva sus solicitudes con Bearer a la API. `Spa:Url` sigue disponible para apuntar a un cliente HTTPS externo.
- Build limpio, MSBuild de Visual Studio 2022 y publicación Release de .NET 8 correctos. En Edge, con el puerto 5173 apagado, se verificaron el catálogo desde Gestión, la recarga, el retorno a Gestión y la entrada directa a Facturas. Las rutas de archivos ausentes y el intento de leer la configuración bajo el prefijo devolvieron 404.
- Pasaron las 859 pruebas .NET 8 y las 89 pruebas de Vitest. El PR de continuidad es el #8.

## Estado actual — 2026-12-03 (filtros del catálogo: inactivos y existencia)

### Estado actual del proyecto

- **Problema encontrado:** el catálogo de la SPA no podía mostrar productos inactivos. `GET /api/productos` usaba el filtro global `IsActive` de EF, así que la insignia «Inactivo» de `EstadoExistencia` nunca aparecía en la lista. Los agotados sí se veían, pero solo había la casilla «Solo con existencia» (no había forma de ver solo los agotados o los que están bajo el mínimo), y la SPA no usaba el filtro `categoriaId` que la API ya tenía.
- **API:** `GET /api/productos` acepta `estado` (`Activos` por defecto, `Inactivos`, `Todos`; reutiliza `FiltroEstado`/`FiltrarPorEstado` de la Web) y `existencia` (`Todas`, `ConStock`, `Agotados`, `BajoMinimo`; enum nuevo `FiltroExistencia`). `soloConStock=true` sigue funcionando como `ConStock`; combinarlo con otra existencia da 400. Sin parámetros responde igual que antes (Nueva venta y Newman no cambian). `docs/api/openapi.json` regenerado.
- **SPA (`Catalogo.tsx`):** selects de Categoría (solo con `Categorias.Ver`; si la carga falla, se oculta), Estado y Existencia, y botón «Limpiar filtros». Por defecto pide `estado=Todos`: el vendedor ve los descontinuados con la insignia «Inactivo» y el botón Agregar deshabilitado.
- **Web MVC:** `Productos/Index` ya tenía filtros de Estado (Activos/Inactivos/Todos), categoría, precio y existencia; no se tocó.
- Pruebas: TC239–TC240 en `CatalogoApiTests` (+ fila en `docs/11`); .NET completo en net8.0 en Linux: 856/864 (8 omitidas por RabbitMQ); Vitest 91/91 (2 nuevas, 1 ajustada). Captura revisada con datos simulados a 1366 px.

### En qué falló

- La primera versión de las pruebas sembraba el producto descontinuado con `IsActive = false`, pero `ApplicationDbContext.SaveChanges` activa toda entidad nueva: hay que desactivarlo en un segundo guardado. Además la `Theory` reutilizaba el mismo sufijo (categoría con nombre único) en cada fila; se pasó a un solo `Fact`.
- La prueba de la SPA para el filtro de categoría falló porque `PERMISOS_VENDEDOR` de `apiFalsa.tsx` no incluye `Categorias.Ver`, aunque el Vendedor real sí lo tiene (`MatrizPermisos.cs`).

### En qué podemos mejorar

- `net10.0` y Playwright (canal Edge) no se pudieron correr en este entorno Linux: correr `./scripts/probar-todo.ps1` en Windows.
- Newman no tiene casos para `estado`/`existencia`; agregar dos solicitudes a la carpeta del catálogo.
- `PERMISOS_VENDEDOR` de la API falsa no refleja la matriz real (le falta `Categorias.Ver`).
- Podría mostrarse un resumen (n.º de agotados / bajo mínimo) encima de la tabla.

### Qué hicimos para resolverlo

- Desactivar en un segundo `SaveChanges` en `SembrarConInactivoAsync` y un solo `Fact` con todas las combinaciones.
- Pasar `[...PERMISOS_VENDEDOR, 'Categorias.Ver']` en la prueba del filtro de categoría.

### Próximos pasos

1. Correr `probar-todo.ps1` en Windows (net10.0 + Playwright) y actualizar la columna de TC239–TC240.
2. Agregar los casos de `estado`/`existencia` a la colección de Newman.

## Estado actual — 2026-12-03 (guía de pruebas de la API en Postman)

> Actualización: la guía `docs/12` se rehízo sobre la rama de autorización de ventas (PR #9): 47 solicitudes y 67 aserciones, token de supervisor en lugar del de almacén, carpeta 3 con venta pendiente, autorización y rechazo, y el login único hacia `/punto-de-venta/sso`.

### Estado actual del proyecto

- Nueva guía `docs/12_PRUEBAS_API_POSTMAN.md`: preparar Postman (SSL de localhost, importar colección y entorno, contraseña en *Current value*), cadena de variables entre carpetas, Collection Runner, ejecución manual, tabla de los 38 casos con código esperado y qué valida cada uno, Newman, capturas sugeridas (`121_` a `126_`) y problemas frecuentes.
- Enlazada desde `README.md` y `docs/INSTRUCCIONES_APERTURA.md` (sección 8). La colección y el entorno no cambiaron.

### En qué falló

- Nada que corregir en código. La guía no se ejecutó desde la app de Postman: la sesión corre en la nube, sin acceso a la PC del usuario.

### En qué podemos mejorar

- Tomar las capturas `121_` a `126_` en Postman e incluir una sección «Pruebas de la API con Postman» en el Informe Técnico Parte 3.
- El informe, el guion y la presentación de la Parte 3 aún citan 31 solicitudes / 40 aserciones; el resultado vigente es 38 / 56.
- `NovaTech.postman_environment.json` guarda contraseñas de desarrollo en *Initial value*; conviene dejarlas vacías y documentar que se ponen en *Current value*.

### Qué hicimos para resolverlo

- Se documentó el límite de 5 tokens por minuto (429 al repetir la corrida) y el ajuste *follow redirects* de la carpeta 6.

## Estado actual — 2026-12-01 (login único Web → SPA, Newman y .NET 10)

### Estado actual del proyecto

- **Un solo login, el de la Web.** La SPA ya no tiene formulario de contraseña. Sin sesión, `Login.tsx` redirige a `GET /Account/AutorizarSpa?state=…&desafio=…` (PKCE S256, `auth/inicioSesionUnico.ts`). La Web usa su cookie (o su login) y responde `302` a `{Spa:Url}sso#codigo=…&state=…`. `Sso.tsx` borra el fragmento, valida el `state` y canjea en `POST /api/auth/intercambio` (`AuthApiController`, límite «intercambio» de 10 por minuto). `CodigosAccesoSpa` guarda el SHA-256 del código: un solo uso, 60 s, máximo 10 000 pendientes, comparación en tiempo constante.
- **Cerrar sesión** en la SPA descarta el token y abre `GET /Account/Logout`, que solo confirma; el `POST` con antifalsificación cierra la cookie. El estado `saliendo` evita que `/login` dispare otro inicio mientras el navegador sale.
- La CSP (`EncabezadosSeguridadMiddleware`) agrega el origen de `Spa:Url` a `form-action`: el `POST` del login termina en el `302` hacia `/sso` y el navegador aplica esa directiva a la redirección.
- `POST /api/auth/token` se mantiene para Swagger, Postman y clientes sin navegador (Paso 4).
- **Newman:** colección con `GET /api/categorias` (también fija `categoriaId`) y la carpeta «6. Login único Web → SPA» (login de la Web con antifalsificación, `AutorizarSpa` con PKCE, canje 200, reuso 401 y canje vacío 400). Resultado contra la Web real: **38 solicitudes, 56 aserciones, 0 fallidas** (`docs/evidencias/120_newman_login_unico.txt`).
- `DocumentacionApiTests` normaliza los saltos `\r\n` de los comentarios XML al exportar `docs/api/openapi.json`: el archivo sale igual en Windows y Linux.
- **.NET 10 verificado en esta máquina:** con `global.json` apuntando temporalmente a 10.0.300, compilación de la solución con 0 advertencias y 0 errores, y pruebas 849/857 en net10.0 y en net8.0 (8 omitidas por RabbitMQ). MSBuild de Visual Studio 2026 (18.12) con el `global.json` del repositorio compila sin NETSDK1045. `global.json` quedó sin cambios.
- Pruebas nuevas TC228–TC238 (`InicioSesionUnicoTests`, `CodigosAccesoSpaTests`, `LayoutTests`) en `docs/11`. SPA: Vitest 89/89 y Playwright 2/2. Recorrido real en Edge contra la Web y la SPA: SPA sin sesión → login de la Web → catálogo; «Sistema completo» y «Punto de venta» sin volver a pedir clave; recargar la SPA recupera la sesión; cerrar sesión en la SPA → confirmación → la SPA vuelve a pedir el login de la Web.
- Documentación actualizada: `README.md`, `docs/10` (sección «Login único Web → SPA»), `docs/11`, `docs/INSTRUCCIONES_APERTURA.md` y `clients/novatech-spa/README.md`.

### En qué falló

- El primer recorrido real se quedó en el login: la CSP `form-action 'self'` bloqueaba la redirección del `POST` del login hacia la SPA. Ninguna prueba de integración lo detectaba, porque `HttpClient` no aplica CSP.
- Cerrar sesión desde la SPA volvía a entrar sola: `salir()` limpiaba la sesión, `RutaProtegida` llevaba a `/login` y este iniciaba otro login único, cuya redirección pisaba la de `/Account/Logout`.
- Newman: el sandbox de Postman ya declara `CryptoJS` (redeclararlo da `SyntaxError`) y no tiene `URL`. Además, las corridas fallidas seguidas agotaron el límite de 5 tokens por minuto (429 en cascada).
- Prettier sin configuración en el repositorio reformateó archivos ajenos al cambio. Se revirtieron y se reaplicaron solo los cambios propios.

### En qué podemos mejorar

- Los códigos pendientes viven en memoria: con varias instancias de la Web hace falta un almacén compartido (Redis o la base).
- Cerrar sesión en la Web no revoca un JWT ya emitido en otra pestaña de la SPA (dura hasta 30 min; la API sí rechaza usuarios desactivados o con rol cambiado). Se podría agregar una lista de revocación por `jti`.
- La SPA no tiene ESLint ni configuración de Prettier; conviene fijar una (ancho 140, comillas simples) y aplicarla en un commit aparte.
- `probar-todo.ps1` no corre Newman: se ejecuta aparte con `scripts/demo-flujo-integral.ps1`.

### Qué hicimos para resolverlo

- `form-action 'self' {origen de Spa:Url}` y la prueba TC235.
- Estado `saliendo` en `AuthContext`; la prueba de cierre de sesión comprueba que la última redirección sea `/Account/Logout` y que no haya un segundo `AutorizarSpa`.
- Scripts de Postman con `require('crypto-js')` y lectura manual del `Location`; Newman se volvió a correr con la Web recién iniciada.

## Estado actual — 2026-12-01 (identidad visual única entre la Web y la SPA)

### Estado actual del proyecto

- La Web MVC adopta la estética de la SPA: cabecera oscura con degradado, marca «N» (`Views/Shared/_Marca.cshtml`, mismo SVG que `Layout.tsx`), menú horizontal con desplegables de Bootstrap, pie común y login dividido (panel de marca + tarjeta). `wwwroot/css/site.css` define los mismos tokens que `estilos.css` y ajusta Bootstrap (tarjetas, botones, tablas, formularios) a ellos. Favicon común.
- Las dos apps se enlazan: la Web muestra «Punto de venta» (configuración `Spa:Url`, solo URL https absoluta y solo con `Ventas.Crear` o `Facturacion.Emitir`); la SPA muestra «Sistema completo» (`URL_SISTEMA_COMPLETO`, raíz de `VITE_API_URL`). La insignia de la marca distingue «Gestión» (Web) de «Ventas» (SPA). Ambas usan 1400 px de ancho máximo.
- Siguen siendo dos aplicaciones (el Paso 6 exige un cliente consumidor independiente de la API). El login quedó unificado en la entrada siguiente.
- `src/Directory.Build.props`: `net10.0` solo se agrega si MSBuild es 18+ **y** el SDK resuelto es 10+. Antes, VS 2026 con el SDK 8 instalado (lo elige `global.json`) fallaba con NETSDK1045.
- Verificación: .NET 824/824 en net8.0 (8 omitidas, 3 nuevas en `LayoutTests`); Vitest 88/88 (1 nueva); Playwright del repositorio 2/2; revisión en navegador a 1366 px y 390 px (Web) y 1366 px (SPA, contra la API real).

### En qué falló

- Con la cabecera horizontal, los ocho menús de la Web no cabían a 1366 px: «Punto de venta» se partía y aparecía desplazamiento horizontal.
- Bootstrap usa `--bs-body-bg` como fondo de campos y tablas; al cambiar el fondo de página quedaron grises.
- La condición inicial con `$(NETCoreSdkVersion)` no evalúa: esa propiedad no existe aún cuando se importa `Directory.Build.props`.

### En qué podemos mejorar

- Las vistas internas de la Web siguen usando clases de Bootstrap; el tema las acerca a la SPA, pero no son los mismos componentes.
- La versión del SDK se toma de la ruta en `CustomAfterDirectoryBuildProps` (detalle interno del SDK). Si cambia, se vuelve al criterio anterior (solo versión de MSBuild).
- La compilación `net10.0` quedó verificada en la entrada del login único.

### Qué hicimos para resolverlo

- Se quitó «Inicio» (lo cubre la marca), «Cerrar sesión» pasó al menú del usuario, el nombre se trunca y la insignia se oculta entre 1200 y 1399 px.
- Se fijó `--bs-table-bg` y el fondo de `.form-control`/`.form-select` al color de superficie.
- Se leyó el SDK desde `CustomAfterDirectoryBuildProps`, que `Sdk.props` define antes de importar `Directory.Build.props`.

## Estado actual — 2026-12-02 (alta de clientes y productos en la SPA)

### Estado actual del proyecto

- La SPA tiene `/clientes/nuevo` (enlace «Nuevo cliente» en el menú) y `/productos/nuevo` (botón «Nuevo producto» en el catálogo). Solo aparecen con `Clientes.Crear`, o con `Productos.Crear` y `Categorias.Ver`.
- Código nuevo en `clients/novatech-spa/src/altas/`: `validacion.ts` (reglas de forma en el navegador y conversión de los errores 400 de la API a su campo), `Campo.tsx` (campo accesible) y `AvisoErrorAlta.tsx`. `errores.ts` explica `Duplicado`, `CategoriaNoDisponible` y `PrecioMenorQueCosto`.
- API: `GET /api/categorias` (`CategoriasApiController`, categorías activas ordenadas, permiso `Categorias.Ver`), cubierto por TC227.
- Verificación: .NET 829/829 en net8.0 y en net10.0 con RabbitMQ real; Vitest 87/87 (22 nuevas); Playwright del repositorio 2/2; `dotnet format` con el SDK 10 sin avisos. Prueba en navegador real (Chromium) contra la API con SQL Server 2022: 201, 400 por campo (RNC con dígito verificador inválido), 409 de cliente y de SKU repetidos, sin desborde a 390 px. Capturas `docs/evidencias/111` a `114`.

### En qué falló

- El primer arranque de la Web fue antes de que SQL Server aceptara conexiones. Hubo que relanzarla.
- El título de éxito repetía la palabra cuando el nombre empezaba igual («Producto Producto…»). Ahora el nombre va entre comillas.
- El script de captura móvil navegaba recargando la URL, y eso pierde la sesión, que vive en memoria. Se cambió para entrar por el enlace del catálogo.

### En qué podemos mejorar

- La SPA solo registra: editar y desactivar clientes o productos sigue en la aplicación MVC. Si se quiere en la SPA, la API necesitaría `PUT` con control de concurrencia (`RowVersion`).
- Newman no cubría `GET /api/categorias` (resuelto en la entrada del login único).

### Qué hicimos para resolverlo

- Se esperó a SQL Server antes de iniciar la Web, se ajustó el título y se rehízo la captura móvil por el enlace.

## Estado actual — 2026-12-01 (cierre de documentación final)

### Estado actual del proyecto

- `README.md` refleja las tres partes terminadas, la arquitectura real, la tabla de la API, el arranque rápido, los resultados de las pruebas y el equipo.
- `docs/INSTRUCCIONES_APERTURA.md` tiene la sección 8 «Parte 3: API, mensajería y SPA» (Docker, Worker, SPA, Swagger y Postman), siete proyectos, 828 pruebas y cuatro problemas frecuentes nuevos.
- Los entregables de la Parte 3 incluyen el alta de clientes y productos por la API y las cifras del 01/12. El informe `.docx` y la presentación `.pptx` se regeneraron desde sus scripts; las diapositivas 3, 4 y 11 se revisaron renderizadas.
- Nuevos: `docs/entregables/Reparto_Exposicion_Parte3_ISO720.md` y la evidencia `docs/evidencias/110_newman_alta_api.txt`.

### En qué falló

- Reporté «191 avisos de `dotnet format`» corriendo el formateador del SDK 8. Con el SDK 10, el que usa el equipo en Windows, tanto `master` como esta rama pasan `--verify-no-changes` sin avisos. Apliqué el formato antes de comprobarlo y lo revertí: partía las listas de permisos y de números en letras en un elemento por línea.

### En qué podemos mejorar

- Antes de reportar un problema de herramientas, comprobarlo con la misma versión que usa el equipo (aquí, el SDK 10 en un worktree sin `global.json`).
- El reparto de la Parte 3 sigue la asignación de diapositivas que ya traía la presentación; el equipo puede ajustarlo.

### Qué hicimos para resolverlo

- Verificamos `dotnet format` con el SDK 10 y revertimos el formato. `dotnet list package --vulnerable` y `npm audit` de la SPA no reportan vulnerabilidades.
- Al abrir el `.docx` hay que aceptar la actualización de campos para llenar la tabla de contenido.

## Estado actual — 2026-12-01 (alta de clientes y productos por la API)

### Estado actual del proyecto

- Rama `claude/lucid-franklin-7f220q`. La API REST incluye `POST /api/clientes` y `POST /api/productos`. Ambos usan la misma lógica que los formularios MVC: `IClienteService.CrearAsync` e `IProductoService.CrearAsync` devuelven `ResultadoCreacion` con el id creado y el motivo del rechazo.
- Códigos de respuesta: 201 con `Location`, 400 datos inválidos, 403 sin permiso, 409 `Duplicado` (documento, email o SKU) y 422 `CategoriaNoDisponible` o `PrecioMenorQueCosto`.
- Pruebas TC220–TC226 en `src/NovaTech.Tests/Api/AltaCatalogoApiTests.cs`. Se actualizaron la matriz (`docs/11_MATRIZ_PRUEBAS_PARTE3.md`), `docs/api/openapi.json`, la colección Postman y `docs/10_PARTE3_API_MENSAJERIA_SPA.md`.

### En qué falló

- Antes de este cambio, `ProductoService.CreateAsync` no comprobaba la categoría: un id inexistente terminaba en un error 500 por clave foránea. Ahora responde «La categoría no existe o está inactiva», también en el formulario MVC.
- En dos datos de prueba supuse mal: la cédula `00000000000` sí pasa el dígito verificador, y `SaveChanges` fuerza `IsActive = true` en las altas, así que una categoría inactiva se debe desactivar en un segundo paso.

### En qué podemos mejorar

- La fábrica de pruebas (`NovaTechWebFactory`) crea el `DbContext` sin `IUsuarioActual`. Por eso las pruebas de integración no verifican `CreatedBy`; la auditoría solo se cubre con la prueba unitaria de `SeguridadYReportesTests`.
- La colección Postman usa `categoriaId = 1`, que es la primera categoría semilla de una base nueva. La API no tiene `GET /api/categorias`.
- La SPA todavía no tiene pantallas de alta: consumir estos endpoints es el siguiente paso si se quiere.

### Qué hicimos para resolverlo

- Contratos públicos propios (`SolicitudCliente`, `SolicitudProducto`), separados de los ViewModels, con validación de documento y de enum desconocido. El mapeo motivo → HTTP vive en `MapeoErroresApi`.
- Un alta simultánea que choca con el índice único (`DbUpdateException`) responde 409 en lugar de 500.
- Verificación completa en la sesión remota (Linux), equivalente a `./scripts/probar-todo.ps1 -ConRabbitMq`: RabbitMQ real con `docker compose`; suite .NET **828/828 en net8.0 y 828/828 en net10.0**, 0 omitidas; SPA con build y typecheck OK, Vitest 65/65 y Playwright 2/2 en Chromium (Edge no existe en Linux; se usó un config temporal con `channel` en blanco). Newman contra la Web con SQL Server 2022 en Docker (base desechable): **31 solicitudes, 40 aserciones, 0 fallidas**. net10.0 se corrió desde un worktree temporal sin `global.json`, igual que en la corrida de Windows.

## Estado actual — 2026-11-29 (cierre de los entregables de la Parte 3)

### Estado actual del proyecto

- Rama `agentes/04-revision-facturacion`. El informe Word, la presentación PowerPoint y ambos generadores están en `docs/entregables/`.
- La matriz conecta 150 identificadores consecutivos (TC70–TC219) con los métodos de prueba. Los últimos siete identificadores se asignaron a pruebas existentes de la revisión de facturación.

### En qué falló

- Algunas referencias apuntaban a vistas eliminadas o usaban capturas de la SPA para describir la plantilla Razor. Los entregables también agrupaban los resultados de Newman y EF bajo un comando que ejecuta las suites .NET y SPA.

### En qué podemos mejorar

- La tabla de contenido del DOCX se llena al actualizar los campos en Word. La guía de regeneración documenta ese paso para la entrega final.

### Qué hicimos para resolverlo

- Retiramos las vistas y estilos de «Próximamente» sin consumidores. `StagingController` conserva las redirecciones de compatibilidad y verifica los permisos.
- Corregimos las referencias de arquitectura y de evidencia. Regeneramos el informe y la presentación a partir de sus scripts y verificamos la integridad de los paquetes y el renderizado de las secciones modificadas.
- Atribuimos Newman y las migraciones a la ejecución del 26/11 registrada en `docs/evidencias/LEEME_ejecucion.md`.
- Ejecutamos `./scripts/probar-todo.ps1 -ConRabbitMq` con el broker saludable. .NET 8 y .NET 10 aprobaron 817 pruebas cada uno, con cero fallidas y cero omitidas. Pasaron el build y el typecheck de la SPA, Vitest (65/65) y Playwright en Edge (2/2, casos de login y catálogo con la API interceptada).

## Estado actual — 2026-11-27 (presentación, anulación y módulos)

### Estado actual del proyecto

- La plantilla web de prefacturas, facturas y notas muestra el total en un solo bloque. El emisor y el comprobante comparten fila cuando hay espacio. En móvil, la tabla de productos tiene desplazamiento propio.
- Facturas emitidas ofrece «Anular factura». El detalle también permite «Registrar devolución». Cada acción tiene su propio formulario y confirmación. La anulación total conserva la factura original y emite la E34 vinculada al comprobante.
- Clientes incluye «Historial de créditos» y permite abrir el estado de cuenta desde la ficha del cliente. Administración incluye «Parámetros del sistema», una consulta de solo lectura del emisor, las reglas de facturación y los rangos e-NCF para el rol Administrador.

### En qué falló

- El total web vivía en dos celdas separadas. El encabezado dependía de los anchos intrínsecos del emisor y del título fiscal. En el PDF de cuadre, el relleno exterior interrumpía los bordes y fondos de los subtotales y del neto.
- El formulario compartido nombraba el documento fiscal antes que la operación solicitada. En la primera prueba de Edge, el botón llegó a estar disponible antes que el script de confirmación.
- Historial de créditos y Parámetros del sistema apuntaban a pantallas informativas sin acceso al flujo operativo.

### En qué podemos mejorar

- La edición de parámetros fiscales requiere definir permisos, auditoría y efectos sobre comprobantes futuros. La pantalla actual consulta valores vigentes.
- La SPA de ventas todavía tiene un alcance más acotado que Razor. Los flujos de prefactura, devoluciones y administración se operan desde la aplicación principal.

### Qué hicimos para resolverlo

- Agrupamos la etiqueta y el importe, ajustamos el encabezado adaptable y aplicamos el fondo y los bordes de los totales PDF antes del relleno interno.
- Abrimos la operación elegida desde el detalle y cargamos el script de confirmación antes del formulario. Contrastamos el flujo de devolución parcial y reversión y consultamos el uso fiscal de la E34. [Odoo](https://www.odoo.com/documentation/16.0/applications/finance/accounting/customer_invoices/credit_notes.html) · [Reglamento de la DGII](https://dgii.gov.do/legislacion/decretos/Documents/2024/Decreto587-24.pdf)
- Reutilizamos Estado de cuenta e incorporamos una consulta administrativa que proyecta solo datos de facturación. Las dos direcciones de «Próximamente» redirigen a sus destinos con los permisos correspondientes.
- Pasaron 817 pruebas en .NET 8 y 817 en .NET 10. Edge verificó las vistas de factura y prefactura, la factura a 390 px, la confirmación con carga lenta, el historial, los parámetros y la descarga del PDF de cuadre. Se revisó el PDF renderizado y se eliminó la base temporal de la prueba.

## Estado actual — 2026-11-27 (revisión de facturación)

Alcance confirmado por el usuario: demostración funcional de facturación electrónica simulada, sin despliegue ni homologación fiscal de producción. La numeración automática y una nomenclatura fácil de reconocer son requisitos primordiales.

### Estado actual del proyecto

- Numeración automática verificada: `P-AAAA-000001` al guardar prefactura; al emitir, `V-AAAA-000001` para la venta y `F-AAAA-000001` para la factura. La nota usa `NC-AAAA-000001`; el e-NCF simulado usa `E31`, `E32` o `E34` seguido de diez dígitos. Cada prefijo tiene su propio contador; el año es el de emisión en hora dominicana y el contador interno continúa al cambiar de año. Ningún formulario solicita escribir estos números.
- La Web Razor guarda, edita, previsualiza y borra prefacturas pendientes sin tocar inventario ni consumir e-NCF. La factura emitida permanece en el historial; la venta se anula mediante una nota de crédito E34 total, o se corrige con una parcial.
- La emisión compara el total confirmado en la vista previa con el total recalculado al emitir; si cambió, revierte la operación y pide revisar el borrador.
- Las notas E34 rechazadas tienen una acción de reemisión con nuevo e-NCF y conservación del comprobante anterior, sin repetir la devolución de inventario ni el ajuste de la cuenta por cobrar. La interfaz hace visible la anulación y distingue prefactura de factura.
- El proveedor fiscal registrado en `Program.cs` sigue siendo `EmisorEcfSimulado`. Los estados «Aceptado» y el identificador de seguimiento no acreditan recepción por la DGII real. La interfaz muestra el aviso de simulación.

### En qué falló

- Antes de esta revisión, la emisión podía recalcular un precio distinto del que el usuario acababa de confirmar en la vista previa.
- Una nota de crédito rechazada dejaba la reversión operativa registrada, pero no ofrecía reemisión de su E34 desde el flujo de la Web.
- La búsqueda de una clave de operación usada por otro vendedor devolvía identificador y número de su prefactura.
- La SPA emite directamente por `POST /api/ventas`; no implementa el flujo persistente de prefactura ni anulación desde esa interfaz.

### En qué podemos mejorar

- Conservar de forma visible el vínculo entre el número `P` original y la factura `F`: al emitir, `Venta.NumeroVenta` cambia de `P` a `V`, y el `P` queda solo en la auditoría. Los rangos e-NCF de demostración (`1..5000`) vencen el 31/12/2027; se debe renovar esa configuración para demos posteriores.
- Mantener visible el carácter simulado de la aceptación. Integración real con la DGII y homologación fiscal quedan fuera del alcance confirmado.
- Si la demostración incluye notas E34 sobre facturas de más de 30 días, adaptar indicador XML y tratamiento de ITBIS; hoy el servicio aplica la misma fórmula a todas las fechas.
- Definir la conciliación operativa cuando una factura o nota sigue pendiente de respuesta; en ese intervalo ya existen movimientos de inventario y cuenta por cobrar. Una factura cuyo comprobante no está aceptado no admite nota de crédito hasta reenviarla o reemitirla.
- Llevar a la SPA los endpoints y pantallas de borradores y notas si se pretende que ambos clientes tengan el mismo flujo.

### Qué hicimos para resolverlo

- Se añadieron protecciones para el total confirmado, la privacidad de claves de operación y la reemisión de E34 rechazado; pruebas focalizadas verifican esos casos.
- Se aclararon las acciones de borrar prefactura y anular venta en las vistas, además del carácter simulado del emisor.
- Las suites completas aprobaron 814/814 en .NET 8 y 814/814 en .NET 10, sin omitidas; las pruebas usan datos aislados y no se migró ni alteró `NovaTechDb`. También aprobó la prueba HTTP del total confirmado y `git diff --check` quedó limpio.

## Estado actual — 2026-11-27 (pruebas automatizadas)

Esta sección conserva el estado histórico de las pruebas automatizadas; el estado vigente está al principio del archivo.

### Estado actual del proyecto

- Rama `agentes/03-documentacion`, cambios de esta sesión sin commit. La exploración real añadió la venta V-2026-000045 y factura F-2026-000045 a `NovaTechDb`; no se recreó la base ni se tocó otra.
- RabbitMQ iniciado con Docker Desktop y contenedor `novatech-rabbitmq` saludable. Web y SPA se iniciaron temporalmente para la exploración con Playwright y quedaron detenidas al terminar; Worker permaneció detenido.
- La matriz TC70–TC212 se verificó: 143 IDs únicos, sin huecos y con nombres y líneas que coinciden con los métodos de `NovaTech.Tests`.
- `.NET 8`: 810/810 aprobadas, 0 omitidas y 0 fallidas con RabbitMQ real. `.NET 10`: 810/810 aprobadas, 0 omitidas y 0 fallidas con RabbitMQ real.
- SPA: build y typecheck correctos; Vitest 65/65; Playwright en Edge 2/2 (login y catálogo en escritorio y móvil).
- `./scripts/probar-todo.ps1 -ConRabbitMq` se ejecutó completo y terminó con código 0, sin intervención manual entre suites.
- Exploración adicional con Playwright CLI y Edge contra Web/SPA reales: login, búsqueda, detalle de producto, carrito, emisión de F-2026-000045, descarga y firma `%PDF`, facturas, 404 esperado y cierre de sesión al recargar. Factura y lista móviles sin desbordamiento horizontal. Evidencia: `docs/evidencias/109_exploracion_playwright.md`.

### En qué falló

- El primer intento de Vitest incluyó `e2e/smoke.spec.ts` y falló porque Playwright usa un ejecutor distinto.
- La prueba nueva de 390 px reveló que `document.documentElement.scrollWidth` llegaba a 628 px tras cargar el catálogo. Un elemento oculto para lectores de pantalla dentro de la tabla no quedaba recortado por el contenedor.
- La exploración real encontró el texto «1 artículos en el carrito». Newman no se repitió en esta sesión. La carrera de cobros contra SQL Server real sigue sin prueba automatizada aislada; TC185 la simula en SQLite.

### Qué hicimos para resolverlo

- `scripts/probar-todo.ps1` ejecuta secuencialmente .NET 8, .NET 10, build, Vitest y Playwright; `-ConRabbitMq` inicia el broker y espera su salud.
- Vitest quedó limitado a los archivos de prueba bajo `src/`. Se añadieron `playwright.config.ts` y `e2e/smoke.spec.ts` con API interceptada, sin credenciales ni escrituras a la base de datos.
- `.tabla-contenedor` ahora crea el contexto de posicionamiento de los elementos ocultos; la prueba móvil pasó con `scrollWidth` de 390 px.
- Se añadió a Playwright una aserción del singular del contador; falló antes de corregir `Layout.tsx` y pasó después. Vitest 65/65, Playwright 2/2 y build/typecheck volvieron a pasar.
- `src/NovaTech.Worker/appsettings.Development.json` quedó ignorado por Git para proteger la configuración local.

### En qué podemos mejorar

- Añadir un test de concurrencia en una base SQL Server temporal y aislada; no usar `NovaTechDb` de demostración.
- Convertir el recorrido Playwright contra Web/SPA reales en una suite repetible con una base de datos temporal, para no añadir ventas a la base de demostración en cada ejecución.

## Estado actual — 2026-11-26 (Parte 3, tarea 03, cerrado)

Esta sección conserva el estado histórico del 2026-11-26; el estado vigente está al principio del archivo.

### Hecho y verificado

- Tarea 01 está en `728a255`; Tarea 02 cerró en `df7987d` (`agentes/02-ejecucion-real`). Sin push ni merge.
- La rama actual es `agentes/03-documentacion`, creada desde `df7987d`; Tarea 03 se trabaja en commits propios, sin merge ni push.
- Documentación técnica comprometida: `docs/10_PARTE3_API_MENSAJERIA_SPA.md` (`567cb02`). Matriz comprometida: `docs/11_MATRIZ_PRUEBAS_PARTE3.md` (`9c2b623`), con referencias de fuente corregidas en `676c190`.
- La matriz tiene 143 filas TC70–TC212, una por ID y nombre de método de prueba; ocho casos requieren RabbitMQ real. Fuente de cifras y órdenes: `agentes/hechos.md` (local, no versionar).
- Verificación de la base `df7987d`: builds net8/net10 con 0 advertencias y 0 errores; suites con RabbitMQ real **810 aprobadas, 0 omitidas, 0 fallidas** en ambas versiones. SPA: build/typecheck correcto y **65 pruebas aprobadas**. Newman: **27 solicitudes, 34 aserciones, 0 fallidas**.
- RabbitMQ sigue activo y saludable en `127.0.0.1`. Web y Worker están detenidos; arrancarlos antes de una demo y detenerlos antes de volver a ejecutar las pruebas RabbitMQ reales.
- Evidencia de Tarea 02: `docs/evidencias/LEEME_ejecucion.md`, resumen Newman `docs/evidencias/100_newman_parte3.txt`, ocho capturas `docs/evidencias/100_login_parte3.png` a `107_factura_detalle.png`. Edge automatizado descargó un PDF válido.

### Límites y continuación

- No ejecutar `dotnet ef database drop` ni tocar otra base de datos. `NovaTechDb` contiene datos demo y ventas/facturas creadas durante Newman/SPA; no está limpia.
- Guion de demostración: `docs/entregables/Guion_Demostracion_Parte3.md` (`c57596e`); esquema de 8 diapositivas: `docs/entregables/Presentacion_Parte3_outline.md` (`e475a7a`). Ambos usan pasos y cifras documentados en `agentes/hechos.md`. Los `.pptx`/`.docx` finales los genera una persona; **NO EJECUTADO** por esta tarea.
- **NO EJECUTADA** sesión exploratoria manual humana; el flujo de SPA se comprobó con Edge automatizado.
- `opencode.json`, `src/NovaTech.Worker/appsettings.Development.json` y `agentes/` son locales/no versionados; no incluirlos en commits.
- El intento de invocar el agente QA local de OpenCode no se ejecutó: la CLI cayó al agente predeterminado y el modelo devolvió una llamada a `revisor` como texto JSON. Las revisiones paralelas de sólo lectura sí confirmaron la matriz y las decisiones documentadas.

## Parte 3 — integración (2026-11-24)

Rama `feature/parte3`, integrada a partir de `parte3/api`, `parte3/mensajeria`, `parte3/spa` y `parte3/facturacion` con `git merge --no-ff`. Sin push y sin merge a `master`. Al terminar, `git status` solo muestra `?? .claude/` y `?? CLAUDE.md`.

- **Commits de integración**: `f6d90b8` (api), `bbf01b2` (mensajería), `c97069b` (spa), `86e7731` (facturación), `196824d` (renumeración TC y formato) y `c95bfe2` (migración V30_Parte3 y script SQL idempotente).
- **Pruebas net8.0**: 772 total, 772 aprobadas, 0 fallidas, 0 omitidas (47 s, con RabbitMQ real arriba vía `docker compose`). Sin broker: 765 aprobadas y 7 omitidas (14 s).
- **Pruebas net10.0** (SDK 10.0.303, ejecutadas desde `$TEMP` con la ruta completa del `.sln`, broker arriba): 772 total, 772 aprobadas, 0 fallidas (50 s). Sin broker: 765 aprobadas y 7 omitidas (17 s).
- **Cuadre de cifras**: 594 (api) + 91 de mensajería (606 − 515) + 87 de facturación (602 − 515) = 772. SPA: Vitest 64/64 y `npm run build` sin errores (no afecta al conteo de .NET).
- **Migración `V30_Parte3`**: nueva en `NovaTech.Infrastructure/Migrations` (con su `.Designer.cs`) y snapshot actualizado. Genera `Pagos.ClaveOperacion` (único filtrado), `Pagos.NumeroRecibo` (único filtrado), `Pagos.SaldoAnterior`, `MensajesSalida`, `MensajesProcesados`, `NotificacionesVenta`, `ResumenesVentasDiarios` (con `RowVersion` y check de cantidad) y la secuencia `REC` (Id 8). `docs/script.sql` regenerado de forma idempotente: +219 líneas, 0 eliminadas. `dotnet ef migrations has-pending-model-changes` responde que no hay cambios pendientes. No se ejecutó `database update` ni `database drop`.
- **Build y calidad**: 0 advertencias y 0 errores en net8.0 y net10.0. `dotnet list package --vulnerable --include-transitive` sin paquetes vulnerables en los 7 proyectos. `dotnet format --verify-no-changes` deja solo diagnósticos ENDOFLINE y WHITESPACE por `\r\n` (12296 y 11).

### Conflictos resueltos

- **`Program.cs`**: se conservan los bloques de API REST (primero) y de Mensajería (después, con marca de cierre `// ── fin Mensajería (Parte 3) ──`). Los `using` quedan ordenados.
- **`appsettings.json`**: Jwt, Cors, Mensajeria (`Habilitada=false`) y RabbitMQ (guest).
- **`appsettings.Development.json`**: Jwt:Clave, Mensajeria:Habilitada=true y RabbitMQ novatech/novatech. JSON validado.
- **`EmisionService`**: fusión sin conflictos de texto, con las tres contribuciones: `Motivo` en cada rechazo (api), `_bandejaSalida?.Agregar(new VentaRealizada(...))` antes del `SaveChanges` (mensajería) y los cambios de facturación en `CreditoRechazadoAsync` (usa `PoliticaCobranza.EstaVencida`) y en el comprobante (usa `CalculoVenta.Comprador`).
- **`_Layout.cshtml`, permisos y servicios de facturación**: revisados a mano tras la fusión sin conflictos; `Reportes.Fiscal` presente en `Permisos` y `MatrizPermisos`.

### Renumeración de casos TC

Mensajería usa TC70-TC122 y facturación usaba TC90-TC152, con solapamiento en TC90-TC122. Mensajería conserva sus números. Los 63 casos de facturación suben 33 posiciones (n → n+33) y quedan en **TC123-TC185**.

| Antes (facturación) | Ahora |
|---|---|
| TC90-TC108 | TC123-TC141 |
| TC109-TC119 | TC142-TC152 |
| TC120-TC147 | TC153-TC180 |
| TC148-TC149 | TC181-TC182 |
| TC150-TC152 | TC183-TC185 |

Equivalencias de referencia: TC118 (607 en PDF devuelve 400) es TC151; TC122/TC123 (ReciboDto) son TC155/TC156; TC149 (ruta EstadoCuenta) es TC182; TC150 (antigüedad al corte) es TC183; TC151 (clave de cobro en otra cuenta) es TC184; TC152 (carrera del saldo completo) es TC185. Ningún archivo de `docs/` citaba esos números hasta hoy.

### Paso 3: PagoRegistrado (2026-11-25)

- **Evento**: `PagoRegistrado` en `NovaTech.Mensajeria/Eventos` (clave `pago.registrado`, exchange `novatech.ventas`). Cola `novatech.recibos.pagos` con `.reintento` (TTL 5 s) y `.dlq`, declaradas por Web y Worker. `SerializadorEventos` valida sus ocho campos obligatorios (falta de campo = poison).
- **Productor**: `FacturacionService.RegistrarPagoAsync` agrega el evento por `IBandejaSalida` (opcional, como en `EmisionService`) tras el primer `SaveChanges` (necesita el Id del pago) y antes del commit: dos guardados en la misma transacción. No se emite en el reintento idempotente ni en la carrera.
- **Worker**: `ProcesadorPagoRegistrado` (misma idempotencia por `MensajeProcesado`, auditoría `PagoRegistradoRecibido`, `NotificacionPago`, `.eml` con `ConstructorCorreoRecibo`). `ManejadorEntregas` ahora recibe `IProcesadorEvento` y los nombres de su cola de reintento y DLQ; `ConsumidorVentasRabbitMq` consume las dos colas en el mismo canal.
- **Migración `V31_PagoRegistrado`**: tabla `NotificacionesPago` (`EventoId` único, índice por `PagoId`). `docs/script.sql` regenerado de forma idempotente (+53 líneas, 0 eliminadas). No se aplicó a ninguna base.
- **Pantalla `/Mensajeria`**: el outbox muestra número de recibo e importe de los cobros; nueva tabla «Recibos de ingreso enviados» con descarga `/Mensajeria/Recibo/{id}` (solo Administrador).
- **Pruebas**: TC186-TC203 (25 casos con el Theory de TC192). TC122 se acotó a `Tipo == "VentaRealizada"` porque comparte base con TC201. 797 en net8.0 y net10.0 con broker (0 omitidas); sin broker 789 aprobadas y 8 omitidas.
- **Riesgo**: una cola nueva no cambia las existentes, pero al desplegar sobre un RabbitMQ con colas anteriores solo se crean las tres nuevas; no hay conflicto de argumentos.

### Defectos corregidos durante la integración

- **Orden de `using` en `Program.cs`**: mi resolución del conflicto dejó `NovaTech.Web.Api` antes de `NovaTech.Mensajeria`. Corregido en `196824d`.
- **Colisión de TC90-TC122** entre mensajería y facturación. Corregida renumerando facturación a TC123-TC185 en `196824d`.

### Riesgos

- **Migración sin verificar en SQL Server real**: `V30_Parte3` no se aplicó a LocalDB, por instrucción expresa. Falta comprobar el `InsertData` de `Secuencias` (Id 8, con `IDENTITY_INSERT`) y los índices filtrados sobre una base v2.5 con datos. Si alguien insertó a mano una secuencia con Id 8 en una LocalDB existente, el `InsertData` fallaría.
- **Pagos anteriores**: quedan con `NumeroRecibo`, `ClaveOperacion` y `SaldoAnterior` en NULL. El código los muestra como `S/N-{Id}`. La migración no asigna recibos retroactivos.
- **Pruebas `Categoria=RabbitMQ`** (7): usan las colas reales de la aplicación, y TC120/TC121 las borran y las vuelven a declarar. No deben correrse con una Web o un Worker con `Mensajeria:Habilitada=true` conectados al mismo broker.
- **`EmisionService`**: la bandeja de salida es opcional. Si otro código construye `EmisionService` a mano sin bandeja, no se publica `VentaRealizada` y nada avisa.
- **Entorno**: tras compilar net10.0 con SDK 10, `dotnet list package` con SDK 8 necesita un `dotnet restore` previo porque `project.assets.json` queda desincronizado.
- **OpenAPI**: las pruebas reescriben `docs/api/openapi.json` con LF. El blob es idéntico al de HEAD; con `core.autocrlf=true`, Git lo marca como modificado. Basta `git checkout -- docs/api/openapi.json`.
- **Cifras de facturación**: las pruebas dependen de la hora local dominicana (UTC-4). La prueba de concurrencia real con SQL Server no se ha hecho; TC152 reproduce el orden sobre SQLite con un interceptor.
- **SPA**: solo probada contra una API falsa en Vitest. Un 500 `ErrorEmision` o un 503 `SecuenciaAgotada` se trata como resultado incierto, y el carrito queda bloqueado hasta Reintentar o Descartar.

### Pendiente

- **Paso 3 del contrato §6**: hecho (ver «Paso 3: PagoRegistrado» más abajo). El adjunto PDF del recibo queda fuera: `IExportadorFactura` vive en Application y el emisor sale de `EcfOptions` de la Web; el Worker no referencia Application.
- **Paso 5 del contrato §6**: revisión adversarial con cuatro lentes (seguridad JWT/CORS/IDOR, fallos de mensajería, corrección de facturación y coherencia con el contrato).
- **Paso 6 del contrato §6**: ejecución real con Docker, Web, Worker y SPA. Incluye `dotnet ef database update` contra `(localdb)\mssqllocaldb` (o aplicar `docs/script.sql`), newman, `scripts/demo-flujo-integral.ps1`, capturas en `docs/evidencias/100+` y prueba manual de la SPA contra la API real (certificado HTTPS, CORS, descarga del PDF). La Web en `https://localhost:7180` y la SPA en `https://localhost:5173`.
- **Paso 7 del contrato §6**: documentación final, presentación y guion de la demo.

## v2.5 — Facturación con prefactura y e-CF (2026-11-13)

Rama `feature/v2.5-facturacion`, **sin commits todavía** (todo está en el árbol de trabajo). Spec y plan en `docs/superpowers/`.

- **Qué cambió**: el módulo Ventas desapareció (`VentasController`, `Views/Ventas`, `venta.js`; `/Ventas/*` da 404). Todo vive en `FacturacionController`: prefactura (venta *Pendiente*, editable y borrable, no toca inventario ni e-NCF) → vista previa → emisión como factura electrónica (`EmisionService`: transacción que descuenta, numera y firma; después envía por `IEmisorEcf`) → nota de crédito E34 total o parcial (`NotaCreditoService`, reemplaza a `AnularAsync`) → cobros en la tabla `Pagos`. Motor e-CF en `Application/Ecf` (XML, firma XMLDSig, QR, emisor simulado). Detalle en `docs/08` §3.1 y §3.5; tablas en `docs/04` §3.11.
- **Permisos**: nuevos `Facturacion.Emitir` (Administrador, Supervisor, Vendedor) y `Facturacion.NotaCredito` (Administrador, Supervisor); se eliminó `Ventas.Anular`.
- **Migración** `V25_FacturacionElectronica`: quita `CantidadReservada`/`CantidadDisponible`, crea `ComprobantesElectronicos`, `Secuencias`, `NotasCredito`, `DetalleNotasCredito`, `Pagos`, rellena `Ventas.MetodoPago` y continúa la numeración interna. `docs/script.sql` regenerado.
- **Base local `NovaTechDb`: todavía en la migración de la Parte 2.** No se tocó. Se migrará sola en el próximo arranque en Desarrollo. La migración se probó sobre una copia restaurada de esa base (44 ventas: método de pago rellenado, numeración en 45, facturas antiguas con su NCF serie B consultables) y sobre una base nueva; ambas copias se eliminaron.
- **Catálogo**: `DbInitializer` siembra 27 productos de tienda de electrónicos en RD$ y 6 categorías, por SKU y sin modificar lo existente. Consecuencia: una base anterior conserva sus 11 productos con los precios viejos (escala de dólares) junto a 16 nuevos en pesos, y su historial de ventas queda en la escala vieja. **Para una demostración limpia conviene recrear la base** (`dotnet ef database drop -p src/NovaTech.Infrastructure -s src/NovaTech.Web` y arrancar): salen ~43 facturas E31/E32 aceptadas, cobros, 2 notas de crédito y 3 prefacturas pendientes.
- **Verificación**: 515 pruebas verdes en net8.0 y net10.0, build sin advertencias en ambos, `dotnet format --verify-no-changes` limpio, sin paquetes vulnerables. Recorrido HTTP real (login, prefactura, vista previa, emisión E31 y E32, PDF, XML firmado, nota de crédito parcial, reportes) correcto sobre la copia migrada y sobre la base nueva.
- **net10.0 desde la consola**: `global.json` fija 8.0.100 con `rollForward: major`, que elige el SDK 8 mientras exista, y el SDK 8 solo compila net8.0. Para compilar y probar ambos, ejecutar `dotnet` desde una carpeta fuera del repositorio con la ruta completa de `NovaTech.sln` (usa el SDK 10). Tras alternar de SDK, `dotnet restore --force`.
- **Cookie solo HTTPS**: el inicio de sesión no persiste por `http://`; usar el perfil `https`.
- **Límites conocidos**: el emisor es simulado y el certificado de desarrollo es autofirmado (`App_Data/certificado-pruebas.pfx`, ignorado por git); la estructura del XML no se contrastó con la documentación técnica oficial de la DGII (las descargas dieron 404). Los datos de demostración retrofechan venta y factura pero no la fecha de firma del comprobante. El saldo a favor de una nota de crédito se registra, pero no hay pantalla para aplicarlo a otra factura ni para devolverlo.
- **Pendiente**: commits de la rama; capturas de `docs/evidencias` y entregables (`.docx`, `.pptx`, guion) siguen mostrando el flujo anterior; Parte 3 sin empezar.

## Cierre de la Parte 2 (2026-11-04)

- **Agregado**: entradas y salidas de bodega (`InventarioService.RegistrarMovimientoAsync`, permiso `Inventario.Gestionar`, pantallas `Inventario/Movimiento` y `Inventario/Movimientos`), anulación de ventas (`VentaService.AnularAsync`, permiso `Ventas.Anular`) y contraseñas (`Account/CambiarPassword`, `Usuarios/RestablecerPassword`). TC-47 a TC-54 en `docs/09`. Sin migración: los movimientos se guardan en `RegistrosAuditoria`.
- **Límites conocidos**: no se anula una venta con cobros (faltan notas de crédito); cambiar la contraseña no cierra las otras sesiones abiertas del usuario; no hay recuperación por correo ni 2FA.
- **Entregables regenerados**: informe `.docx` y `.pdf` con el logo real (`_generador/assets/logo_unapec.png`), presentación de 14 diapositivas y `Reparto_Exposicion_Parte2_ISO720.md` (propuesta).
- **Trampa de npm en esta máquina**: `C:\claude` tiene `package.json`, así que `npm install` dentro de `_generador` modifica `C:\claude\node_modules`. Instalar los paquetes en otra carpeta y usar `NODE_PATH` (ver `_generador/README.md`). Si ya pasó, `npm ci` en `C:\claude` lo restaura desde el lockfile.
- **Base local**: la base de demostración de esta máquina tiene dos ventas de prueba anuladas (V-2026-000043 y V-2026-000026) y una entrada de 15 unidades de SKU-NET-001.
- **Pendiente**: Parte 3 (API REST con JWT y mensajería); no hay código. Sin remoto de git; `master` sigue sin integrar la Parte 2.

## Parte 2 (2026-11-03) — estado

- **Código completo y probado** (cifras actualizadas el 2026-11-04): 425 pruebas verdes en net8.0 **y** net10.0 (el SDK 10.0.303 ya está instalado; `global.json` fija 8.0.100 con `latestFeature`, así que para net10.0 hay que usar un `global.json` temporal con 10.0.100). Build sin advertencias, `dotnet format --verify-no-changes` limpio, sin paquetes vulnerables.
- **Docs**: `docs/08`, `docs/09` (TC-12..TC-54), `docs/INSTRUCCIONES_APERTURA.md` §7 (datos de demostración). Entregables generados con `_generador/build_doc_parte2.js` (informe, con Anexo A de evidencias) y `_generador/build_deck_parte2.js` (`Presentacion_Parte2_NovaTech_ISO720.pptx`, 14 diapositivas con notas por presentador).
- **Evidencias**: `docs/evidencias/60`-`93` (dashboards por rol, venta, factura, cobro parcial, inventario, movimientos, anulación, contraseñas, 4 reportes, matriz de permisos, acceso denegado, PDF/Excel exportados).
- **Datos de demostración**: `Seed/DatosDemoSeeder.cs`, activado por `DatosDemo:Habilitar` + `DatosDemo:PasswordUsuarios` (user-secrets; `scripts/setup-dev.ps1 -DatosDemo`). Crea usuarios por rol, ~40 ventas retrofechadas en 90 días pasando por `VentaService`/`FacturacionService`, cobros y dos productos bajo el mínimo. Solo corre si hay ≤ 5 ventas. En esta máquina está activo y la base `NovaTechDb` se recreó con esos datos.
- **Migración**: `Parte2_SeguridadVentasAuditoria` (aplicada en LocalDB; `docs/script.sql` regenerado).
- **Decisión**: se mantuvo cookie + PBKDF2 (no Identity); se agregó bloqueo de cuenta, RBAC por permisos (`MatrizPermisos`), auditoría automática y `RegistrosAuditoria`.
- **Correcciones de la revisión del 2026-11-03**: menú, dashboard y listados de la Parte 1 ahora respetan permisos (antes Almacén/Facturación/Vendedor veían enlaces que daban Acceso denegado; `MenuPorRolTests`); dashboard con indicadores de la Parte 2 (`DashboardIndicadoresTests`); enums con texto legible (`EnumTexto.Texto()` + `[Display]`); `venta.js` ya no marca errores al abrir y detecta crédito por valor, no por texto; `asp-append-version` en JS/CSS locales (había caché de JS viejo); sin MARS en la cadena de conexión (desactivaba los savepoints); `System.Security.Cryptography.Pkcs` 10.0.14 fijado en net10.0; favicon.
- **SQLite vs SQL Server**: SQLite no suma ni ordena `decimal` en SQL; las agregaciones monetarias se hacen en memoria (ver `VentaService`, `ReporteService`, `DashboardService`). No reintroducir `Sum`/`OrderBy` sobre decimales en consultas que corran en las pruebas.
- **Ajustar a gusto del equipo** (`NovaTech.Application/Validation/PoliticaVentas.cs`): descuento máximo por rol y regla de crédito.

# Project Handoff — NovaTech (ISO720 Integrador, Parte 1)

Stack: ASP.NET Core 10 MVC, EF Core 10.0.12 (SQL Server / LocalDB), xUnit 2.9 + FluentAssertions 7.2.
Layout: `src/NovaTech.{Domain,Application,Infrastructure,Web,Tests}`. Two solution files hold the same 5 projects: `NovaTech.sln` at the repo root (classic format, opens in Visual Studio 2017-2026 — this is the one to hand to teammates) and `src/NovaTech.slnx` (XML format, Visual Studio 2026 / CLI only). Docs live in `docs/` (01-07, `script.sql`, `roles/`).
User decisions (binding): LocalDB; keep the Application → Infrastructure dependency (do not invert); minimal cookie auth in Parte 1 (Identity in Parte 2); FluentAssertions 7.x; enums stored as strings; admin seed credentials only from configuration/user-secrets; docs follow the code.

## Current State

- **Parte 1 code is complete (deliverable 6 done).** Plan steps 1-9 are finished. What remains are deliverables 7-9 (consolidated document, screenshots, presentation) and Parte 2.
- **Build**: `dotnet build NovaTech.sln --no-incremental` → 0 errors, 0 warnings, for both target frameworks. The projects multi-target `net8.0;net10.0` (`src/Directory.Build.props`) so the solution also opens in Visual Studio 2022; see `docs/INSTRUCCIONES_APERTURA.md`.
- **Tests**: `dotnet test NovaTech.sln` → **331 passed, 0 failed on each target framework** (662 total; pass `--framework net8.0` or `net10.0` to run just one). Services, validation and model tests run on SQLite in-memory, so unique indexes, FKs and CHECKs are enforced. HTTP integration tests use `WebApplicationFactory` (`Tests/Integracion`). Test names carry the `docs/07` TC id (`TC01_…` to `TC11_…`).
- **Functional matrix (`docs/07` §1)**: on 2026-10-01, TC-01 to TC-11 were run over HTTP against LocalDB (curl with cookie jar + antiforgery token, results cross-checked with `sqlcmd`). **All 11 are Aprobado.** Evidence is in `docs/07` §1.2, and checklist item 6 is ticked.
- **Formatting**: `dotnet format NovaTech.sln --verify-no-changes` is clean for whitespace, style and analyzers at default severity. `.editorconfig` sits at the repo root.
- **Dependencies**: `dotnet list package --vulnerable --include-transitive` → no vulnerable packages. `--deprecated` flags only `xunit 2.9.3` (Legacy; the successor is `xunit.v3`).
- **Database**: migration `InitialCreate`; `has-pending-model-changes` → none. `docs/script.sql` matches a freshly generated idempotent script. In Development, `Program.cs` runs `MigrateAsync()`, `DbInitializer.SeedAsync()` and `AdminSeeder.SeedAsync()`.
- **LocalDB instance (repaired 2026-10-01)**: `(localdb)\MSSQLLocalDB` now runs on SQL Server 2025 LocalDB 17.0.1000.7, and `appsettings.json` works as-is with no overrides. `NovaTechDb` was created fresh with `database update` (clean seed, no TC run data). The temporary instance `(localdb)\NovaTech` was dropped and deleted.
- **Admin login**: `Seed:AdminEmail` = `admin@novatech.com`, `Seed:AdminPassword` = `NovaTech#2026` (shared team dev credential, documented in `docs/INSTRUCCIONES_APERTURA.md` §7). Since 2026-11-05 it lives in `src/NovaTech.Web/appsettings.Development.json` (Development only), so a new machine needs no setup; user-secrets still override it.
- **Git**: 8 commits exist (docs foundation, solution setup, data, application, web, tests, docs alignment, setup script). Uncommitted: `docs/evidencias/`, `docs/entregables/`, the checklist edit in `docs/07` and this file. `git status` also lists `src/NovaTech.Domain/Enums/TipoMovimientoInventario.cs` and `src/NovaTech.Web/Views/{Facturacion,Inventario,Reportes,Ventas}/` as untracked, although S6 below says they were removed; check whether they are leftovers before committing. The nested `ISO720_Integrador/ISO720_Integrador/` folder is an untracked copy.
- **Deliverables 7-9 (done 2026-10-01)**: `docs/entregables/Documento_Tecnico_NovaTech_ISO720.docx` (57 pages; the table of contents is a Word field, so accept the "update fields" prompt on open), `Presentacion_NovaTech_ISO720.pptx` (12 slides, speaker notes per presenter) and `Guion_Demostracion_NovaTech.md`. Screenshots are in `docs/evidencias/` (34 files, including `43_usuarios_passwordhash_TC10.txt`). Checklist items 7-9 in `docs/07` are ticked.
- **Team (group work)**: Yessel Encarnacion (A00117375) leads. The role assignment of the others is a proposal that still needs the team's confirmation: Emmanuel Tejeda (A00117713) Front-End, Saul Enrique (A00117028) Back-End, Jose Vasquez (A00115558) database, Kevin De Los Santos (A00116290) testing and Railinzon Amansio (A00113580) documentation, the last two sharing role 5. Professor: Arnaldo Abreu. Change the `EQUIPO` array in the document generator and the `team` array in the deck generator (both live in the session scratchpad, not in the repo) and in the guion table if it changes.
- **This machine (2026-10-01)**: the .NET runtime `Microsoft.NETCore.App 10.0.12` had disappeared and `dotnet test` aborted; it was reinstalled with `winget install Microsoft.DotNet.Runtime.10 --version 10.0.12`. User-secrets were empty, so `scripts/setup-dev.ps1 -GenerarPassword -OmitirBaseDatos` generated a new admin password (read it with `dotnet user-secrets list --project src/NovaTech.Web`). `NovaTechDb` was dropped and recreated with `database update` after the screenshots, so it is migrated but unseeded until the app starts once.

### How to run (local)
No setup needed: open `NovaTech.sln` and press F5. In Development the first start creates the database, the admin and the demo data. `scripts/setup-dev.ps1` is optional, only to store a different password in user-secrets.
```bash
# --framework is now required: the project multi-targets net8.0 and net10.0.
dotnet run --project src/NovaTech.Web --framework net8.0 --launch-profile https   # https://localhost:7180
```
`AdminSeeder` creates the admin only when that email does not exist yet, so changing the secret later does not change the password of an existing admin. To reset it, `dotnet ef database drop -f -p src/NovaTech.Infrastructure -s src/NovaTech.Web --framework net8.0`, then run the app again.
Stop the app before building again: a running `NovaTech.Web.exe` locks `bin/` and breaks the next build.

## Failures & Root Causes

- **Solution did not compile**: `Cliente.TipoDocumento` was changed from `string` to the `TipoDocumento` enum, but DTOs, views and service mappings were not updated (B1, B2). The views were written against older DTO shapes (`Activo`, `RazonSocial` in the list DTO, `ProductosStockBajo`) and had never been compiled (B3-B5).
- **Tests targeted an API that no longer existed** (`NovaTech.Application.ViewModels`, `NovaTech.Infrastructure.Security`, `Nombre/Apellido`, `Sku`, `Precio`) (B6).
- **EF Core version mix** (R1): Infrastructure referenced `10.0.0-preview.1` while Web/Tests used `10.0.0`, which causes `MissingMethodException` at model build.
- **`MigrateAsync()` with no migrations** (R2): the app crashed on start in Development.
- **Missing 404 view and Staging controller** (R3, R4): every 404 ended in an exception, so TC-11 failed.
- **Global soft-delete filter on all 10 tables with no `IgnoreQueryFilters`** (R5): nothing could be reactivated, the inactive filters returned nothing, and duplicate checks missed inactive rows, so unique indexes threw `DbUpdateException`.
- **Admin could never log in** (R6): the seeded `PasswordHash` was a made-up string in a format `PasswordHasher` does not produce.
- **Admin protection by literal email** (L1): changing the email made the admin deactivatable.
- **No authentication at all** (L6): anyone could create administrators.
- **Seed documents failed the validators**: RNC `130000002` and Cédulas `00100000001`/`00100000002` have invalid check digits.
- **FluentAssertions 8** carries a commercial license.
- **English validation messages in a Spanish UI** (found in S6 while running the matrix): non-nullable value-type fields (`LimiteCredito`, `StockMinimo`, `Estado`, prices) rendered `data-val-required="The X field is required."` and `data-val-number="The field X must be a number."`, and the server showed `The value 'abc' is not valid for X.` / `The value '' is invalid.`. Root cause: MVC adds an *implicit* `RequiredAttribute` and the model-binding messages with its default English resources; the DTOs only localized their explicit attributes.
- **LocalDB `MSSQLLocalDB` unusable** (environment, resolved 2026-10-01): the instance was created by SQL Server 2025 LocalDB (v17), whose binaries had been uninstalled; only 2019 (v15) remained. The event log showed "LocalDB parent instance version is invalid: MSSQL17E.LOCALDB".

## Improvements Identified

- The Application → Infrastructure dependency is kept on purpose (user decision); do not invert. If Parte 2 needs provider independence, introduce `IApplicationDbContext` in Application.
- `CreatedBy`/`ModifiedBy` exist in all tables (`nvarchar(max)`) but are never filled. In Parte 2, set them in `SaveChangesAsync` from the authenticated user (inject an `ICurrentUser` abstraction) and cap them at `nvarchar(256)` through a migration.
- `xunit` 2.9.3 is marked Legacy on NuGet; migrate to `xunit.v3` (GA) when convenient.
- `dotnet format style --severity info` suggests primary constructors (IDE0290) and tuple deconstruction (IDE0042) in controllers and tests. These are cosmetic and were not applied.
- CDN assets are pinned with SRI. If the demo machine is offline or a strict CSP is added, switch to LibMan-restored copies under `wwwroot/lib`.
- EF logs warning 10622 (a required navigation to a filtered entity, e.g. `Venta`→`Cliente`, `Inventario`→`Producto`) because the financial/inventory tables are intentionally unfiltered. Queries rooted in those tables that navigate to `Producto`/`Cliente`/`Usuario` must use `IgnoreQueryFilters()` so the history of inactive masters stays visible.
- Search compares SKU with `ToUpper()` and text with `ToLower().Contains`. This is provider-portable but not sargable on SQL Server. It is fine at catalog size; revisit with a case-insensitive collation if the catalog grows.
- No lockout or rate limiting on login (`Usuario` has no failed-attempt columns), and there is no password reset. Both come with Identity in Parte 2.
- Consider `TreatWarningsAsErrors` now that the build is warning-free.
- `appsettings.json` `DefaultConnection` must stay integrated-auth LocalDB only. Any credentialed connection string goes in user-secrets or environment variables.
- Build and test share `obj/`, so run them serially: concurrent runs fail with MSB3501 file locks. Editing with tools that write CRLF requires `dotnet format whitespace` afterwards (`.cshtml`/`.css` have to be normalized by hand).

## Resolutions Applied

### S1-S2: Foundation and compile (plan steps 1-2)
- Created `src/NovaTech.slnx` with the 5 projects; `src/Directory.Packages.props` (central package management, `EfCoreVersion` = 10.0.12 GA) and `src/Directory.Build.props`. Removed the EF preview, the unused `Microsoft.EntityFrameworkCore.Tools`, the redundant direct `SqlServer` reference in Web, and the unused `Moq`. FluentAssertions → 7.2.2, xunit runner → 3.1.5, Test SDK → 18.10.1.
- B1: `ClienteCreateViewModel.TipoDocumento` is `[Required] TipoDocumento?`, so a missing value fails validation instead of defaulting to `RNC`. `ClienteService.CreateAsync/UpdateAsync` also reject null server-side. `ClienteListItemDto` exposes the enum and `RazonSocial`.
- B2: Clientes Create uses `GetEnumSelectList<TipoDocumento>()`. Edit shows the type read-only and posts it through one hidden input.
- B3-B5: `item.IsActive` in the 4 lists, `RazonSocial` in the client list DTO, and the dashboard reads `ProductosBajoStock` (a list). `@Html.Partial` was replaced with `<partial>`.
- B6: rewrote all tests against the current API, keeping their intent. Removed the TODO, the `// Mocked` comments and the prompt-style comments in `Program.cs`. `.gitignore` extended for test output and secrets.

### S3: Soft delete, schema, business rules (plan steps 3-4, 6)
- R5: the global `IsActive` filter now covers only `Cliente`, `Producto`, `Categoria`, `Usuario`, `Rol`. Services use `IgnoreQueryFilters()` for toggle/reactivate, `GetByIdAsync`/`UpdateAsync`, the inactive/all listings and every duplicate check.
- Schema: CHECK constraints (`CK_Productos_*`, `CK_Clientes_LimiteCredito`, `CK_DetalleVentas_*`, `CK_Inventarios_*`, `CK_Ventas_*`, `CK_Facturas_MontoTotal`, `CK_CuentasPorCobrar_*`); SQL defaults (`GETUTCDATE()`, `IsActive` = 1 with sentinel `true`, `StockMinimo` = 5 with sentinel 5); computed column `Inventario.CantidadDisponible`; enums stored as strings. Migration `InitialCreate` and `docs/script.sql`.
- Optimistic concurrency: `RowVersion` on `Rol`, `Usuario`, `Cliente`, `Categoria`, `Producto`, `Inventario`. Edit forms post it, and `ConcurrenciaOptimista.GuardarSiVersionCoincideAsync` rejects stale versions with `MensajesNegocio.ConflictoConcurrencia`. On a conflict, the Edit POST reloads the current record so the next submit succeeds.
- Business rules, all test-first:
  - TC-03: `LimiteCredito >= 0` checked server-side.
  - TC-07: SKU match is exact and case-insensitive.
  - Search: also matches `Nombre`/`Descripcion`, and `SoloConStock` filters by stock.
  - Paging: results are ordered by `OrderBy(Nombre).ThenBy(Id)` before `Skip/Take`, with page and size clamped.
  - Documents: `DocumentoIdentidadValidator` checks RNC with mod-11 and Cédula with Luhn.
  - Passwords: `PasswordPolicy` and `[PasswordPolicy]` enforce the policy.
  - Messages: `MensajesNegocio` holds the exact `docs/07` texts.
  - Pending sales: a product with pending sales cannot be deactivated.
- L1: admin protection is role-based. The last active `Administrador` cannot be deactivated or have its role changed.
- Tests: SQLite in-memory (`SqliteTestDbContext` emulates rowversion). SQL Server metadata is asserted against a `UseSqlServer` design-time model (`EsquemaSqlServerTests`), and the constraints themselves against SQLite (`RestriccionesBaseDatosTests`).

### S4: Seed and security (plan step 5, L6)
- `PasswordHasher`: PBKDF2-HMACSHA256, 600,000 iterations, 16-byte salt, 32-byte hash, format `v1:iterations:salt:hash`. Comparison is constant-time. It returns `false` instead of throwing on a malformed hash, and it caps iterations at 5,000,000 as a DoS guard.
- `AdminSeeder` (Application) creates the admin from `Seed:AdminEmail`/`Seed:AdminPassword`, which live in user-secrets in dev and in `Seed__*` env vars elsewhere. When they are missing, it logs a warning and skips the admin. An invalid password stops startup with a message that never includes the password. `DbInitializer` no longer migrates or creates users; it seeds valid documents (`130000001`, `130000018`, `00100000009`, `00100000017`), `SKU-SRV-01/02` and 5 Redes products (3 inside 500-3000).
- Cookie auth:
  - `AccountController` handles Login/Logout/AccessDenied. Every failure shows the same message, and an unknown email still runs one decoy PBKDF2 so timing does not reveal which emails exist.
  - `ReturnUrl` only redirects when `Url.IsLocalUrl` accepts it.
  - Cookie `NovaTech.Auth`: HttpOnly, Secure, SameSite=Strict, 30 min sliding expiration.
  - `ValidacionSesionCookieEvents` revokes the session on deactivation or role change.
  - Global `FallbackPolicy` and `AdminOnly` on Usuarios, plus a global `AutoValidateAntiforgeryTokenAttribute`.
  - Security events are logged.

### S5: Web and integration tests (plan steps 7-8)
- TC-11: `Views/Shared/NotFound.cshtml` + `HomeController.Error(404)` through `UseStatusCodePagesWithReExecute`.
- En esta etapa, `GET /Proximamente/{modulo}` (`StagingController`) utilizaba `Navegacion/ModulosProximamente.cs`. La revisión posterior reemplazó las pantallas por redirecciones de compatibilidad y eliminó esos archivos.
- Paginated, searchable lists (`ConsultaListado`, `ResultadoPaginado<T>`, `Paginacion.PaginarAsync`, partials `_BuscadorListado` and `_Paginador`). Details views for Categorias and Usuarios.
- `IDashboardService`/`IRolService` replace direct `ApplicationDbContext` use in controllers. `[Display]` on every form field; `EtiquetaObligatoriaTagHelper` adds required asterisks.
- SRI on CDN assets; `launchSettings.json` (https 7180 / http 5180).
- Integration tests: `NavegacionYErroresTests`, `FlujosCrudTests` (TC-01..09 end-to-end), `AutenticacionTests`, `NovaTechWebFactory` (environment `Testing`, SQLite).

### S6: Verification and docs (plan step 9)
- **Spanish validation messages (TDD)**: wrote `Tests/Integracion/MensajesValidacionTests.cs` first (9 tests, 7 failing on the English texts), then added `Web/Validacion/MensajesValidacionEspanol.cs`, which `Program.cs` wires in through `MensajesValidacionEspanol.Aplicar(options)`. It sets Spanish `ModelBindingMessageProvider` accessors and an `IValidationMetadataProvider`. That provider adds an explicit `RequiredAttribute` with a Spanish message wherever MVC would otherwise add the implicit English one (non-nullable value types or `IsRequired` metadata), and gives Spanish defaults to `Required`/`StringLength` attributes that have no message.
- Ran `dotnet format` (clean), a clean rebuild (0 warnings), the full test suite (331 green), and `dotnet list package --vulnerable` (none).
- Removed dead code flagged by verification: `IProductoService`/`ProductoService.GetAllAsync` (only its own test used it; the catalog uses `BuscarAsync`) and the unused `TipoMovimientoInventario` enum. Aligned table names in docs/01, docs/06 and the TC-05 row of docs/07 to `Inventarios`/`DetalleVentas`.
- Recreated `(localdb)\NovaTech`/`NovaTechDb` with `dotnet ef database drop` + `database update`, started the app (https 7180), logged in as the seeded admin and ran TC-01..TC-11 over HTTP with DB cross-checks: **11/11 Aprobado**. The app was stopped afterwards. `docs/script.sql` was verified identical to a freshly generated script.
- Docs aligned with the code:
  - `docs/07`: Estado column, execution evidence §1.2, checklist item 6 ticked.
  - `docs/04`: plural table names, Inventarios 1:1 in the MER and text, common audit columns (§3.0) instead of partial per-table rows, enum-as-string notes, 4 seeded roles, real index list, FK `NO ACTION`.
  - `docs/03`: project/dependency table and the Application → Infrastructure decision, no repository layer, the 5 filtered tables, real services/partials/enums, new §3.5 on authentication and authorization, corrected SOLID/DRY examples.
  - `docs/05`: real `OnModelCreating` snippet (5 filters), CLI commands with `-p/-s` (list, has-pending-model-changes, drop, script), connection string and user-secrets/env-var sections.
  - `docs/01`: note on the 4 implemented roles vs the 5 profiles, and the Parte 1 auth limitation.
- **LocalDB repair and portable credentials (2026-10-01)**:
  - Backed up `~/VerticeGestion.mdf`/`.ldf` and the instance folder to `~/LocalDB_backup_20261001`.
  - Reinstalled SQL Server 2025 Express LocalDB (`SqlLocalDB.msi` 17.0.1000.7, signed, from the official SSEI bootstrapper via winget). `MSSQLLocalDB` starts again, and `VerticeGestion` is ONLINE and untouched.
  - Dropped and deleted the temporary `(localdb)\NovaTech` instance. `NovaTechDb` lives in `MSSQLLocalDB`, using `appsettings.json` with no overrides.
  - Re-ran TC-01..TC-11 over HTTP on `MSSQLLocalDB`: **11/11 Aprobado**. Then dropped and recreated `NovaTechDb` with a clean seed for the demo.
  - New `scripts/setup-dev.ps1` sets up the admin credentials on any machine (hidden prompt or `-GenerarPassword`, the same policy as `PasswordPolicy`, email normalized). It writes them to user-secrets over stdin, using UTF-8 without BOM: the PowerShell 5.1 pipe adds a BOM that breaks `dotnet user-secrets set`. It then starts LocalDB and applies migrations.
  - `graphify-out/` added to `.gitignore`.

## Next Steps

1. **Stale — do not execute:** this older note proposed dropping the DB before a demo. The 2026-11-26 authorization explicitly prohibits `database drop`; `NovaTechDb` now contains test/demo data. Preserve it unless the owner gives new, explicit authorization and a safe backup plan.
2. **Commit**: the new `docs/evidencias/`, `docs/entregables/` and edits as atomic commits, after deciding what to do with the untracked leftovers listed under Git.
3. **Pending polish on deliverables 7-9**: replace `[LOGO UNAPEC]` on the cover with the real logo image; confirm the role assignment; decide whether the docs should say "Tecnología Open Source II" (as the cover does, per the team) or keep "Tecnologías Propietarias y Open Source II" (as `docs/01` and `docs/roles/*` do); export the .docx to PDF from Word after updating the table of contents; rehearse the demo with the guion.
4. **Parte 2**:
   - Security: ASP.NET Core Identity (lockout, password reset, roles/claims, 2FA), replacing the custom cookie auth and keeping `PasswordHasher` compatibility, or forcing a reset on migration.
   - Auditing: fill `CreatedBy`/`ModifiedBy`.
   - Transactions: sales with atomic inventory updates (add an inventory-movement type when movements are modeled), invoicing, accounts receivable.
   - Reports (PDF/Excel, dashboards) and the "Próximamente" modules.
   - Test stack: migrate to `xunit.v3`.
