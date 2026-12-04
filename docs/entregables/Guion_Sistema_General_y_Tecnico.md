# Guion — Funcionamiento general y técnico de NovaTech

**Duración estimada:** 14 a 16 minutos leído con calma (editorial, no cronometrado con una exposición real).
**Cómo usarlo:** cada bloque tiene lo que se **dice** y una nota **[Mostrar]** con lo que conviene tener en pantalla. Las partes marcadas **NUEVO** son lo agregado en las últimas ramas (del 01 al 03/12/2026); lo demás es lo establecido desde las Partes 1 y 2 y la base de la Parte 3.

---

## 0. Apertura (0:00 – 1:00)

> «NovaTech es un sistema de gestión empresarial para una empresa que trabajaba con procesos manuales y hojas de cálculo. Cubre clientes, productos, inventario, ventas, facturación electrónica (e-CF) y cuentas por cobrar. Se construyó en tres partes acumulativas: la Parte 1 puso la base —arquitectura y datos—, la Parte 2 la hizo segura y operativa, y la Parte 3 la abrió al exterior con una API, mensajería y una aplicación React. Hoy les explico cómo funciona por dentro y qué se agregó en la última etapa.»

**[Mostrar]** el diagrama de arquitectura del `README.md` (Web, SPA, SQL Server, Outbox → RabbitMQ → Worker).

---

## 1. Visión general del sistema (1:00 – 3:00)

> «El sistema son siete proyectos .NET y un cliente React, y la regla de oro es la dirección de las dependencias: lo de arriba conoce lo de abajo, nunca al revés.»

| Proyecto | Para qué sirve (una frase) |
|---|---|
| `NovaTech.Domain` | Entidades, enums, permisos y la matriz rol → permisos. No depende de nada. |
| `NovaTech.Infrastructure` | `ApplicationDbContext` (EF Core), configuraciones Fluent, migraciones y semillas. |
| `NovaTech.Application` | Las reglas de negocio: ventas, facturación e-CF, cartera, reportes, outbox. |
| `NovaTech.Web` | Pantallas MVC con Razor **y** la API REST bajo `/api`. |
| `NovaTech.Mensajeria` | Los eventos (`VentaRealizada`, `PagoRegistrado`), la topología y el publicador de RabbitMQ. |
| `NovaTech.Worker` | Servicio aparte que consume los eventos. |
| `NovaTech.Tests` | Unitarias, integración con `WebApplicationFactory` y pruebas con RabbitMQ real. |
| `clients/novatech-spa` | La SPA en React 18 + Vite + TypeScript. |

> «La idea central: **una sola lógica de negocio**. El formulario MVC, la API REST y la SPA terminan llamando a los mismos servicios de `Application`. Por eso una regla —por ejemplo, que el precio no puede ser menor que el costo— se escribe una vez y vale en los tres caminos.»

**Stack:** .NET 8 y .NET 10 (multi-target), ASP.NET Core MVC + Web API, EF Core Code First, SQL Server (LocalDB en desarrollo), RabbitMQ 4 en Docker, QuestPDF y ClosedXML para PDF y Excel.

---

## 2. Lo establecido desde siempre (3:00 – 8:00)

### 2.1 Parte 1 — Arquitectura y datos (3:00 – 4:00)

> «Desde el inicio el sistema es **N-Capas con MVC** e inversión de dependencias: los controladores dependen de interfaces como `IClienteService`, no de implementaciones. La persistencia es **Code First** con EF Core: el modelo en C# genera la base mediante migraciones, y el mismo esquema se entrega como script SQL idempotente.»

- Todas las entidades heredan de `BaseEntity`: `Id`, fechas y usuario de creación/modificación e `IsActive`.
- **Borrado lógico (soft delete):** desactivar no elimina; un filtro global oculta lo inactivo.
- Los enums se guardan como texto, no como número, para que la base sea legible.
- CRUD completo con búsquedas multicriterio de clientes, productos, categorías y usuarios.
- Validación de RNC (módulo 11) y cédula (Luhn).

### 2.2 Parte 2 — Seguridad, reportes y procesos (4:00 – 6:00)

> «La Parte 2 convirtió el CRUD en un sistema controlado.»

- **Autenticación por cookie** (`NovaTech.Auth`: HttpOnly, Secure, SameSite=Strict, 30 minutos deslizantes). Contraseñas con **PBKDF2-HMAC-SHA256, 600 000 iteraciones** y sal; mensaje de error siempre idéntico; **bloqueo de 15 minutos tras 5 intentos fallidos**.
- **RBAC:** cada permiso es también una política de ASP.NET Core. La matriz vive en un solo lugar (`MatrizPermisos.cs`) y la consultan el servidor, el menú y la pantalla de Roles y Permisos. Roles: Administrador, Supervisor, Vendedor, Almacén y Facturación.
- Tres niveles de control: **rol/permiso**, **fila** (un vendedor solo ve lo suyo; cambiar el ID en la URL da 404, contra IDOR) y **atributo** (el descuento máximo depende del rol: 30 %, 20 %, 10 %).
- **Auditoría** de acciones y protección web: HTTPS/HSTS, CSRF global, Content-Security-Policy y cabeceras de seguridad.
- **Reportería** con exportación a PDF y Excel (ventas, productos más vendidos, inventario, cuentas por cobrar).
- **Venta transaccional:** el precio nunca viene del formulario, se lee de la base; el stock se descuenta con un `UPDATE` condicionado; el crédito del cliente se valida. Desde la sección 3.6 eso ocurre al **autorizar** la venta, no al registrarla.
- **Cobros y anulación**, y **cuentas por cobrar** con cobros parciales.

### 2.3 Parte 3 (base) — Facturación electrónica, API, mensajería (6:00 – 8:00)

> «Sobre eso se montó la facturación electrónica y la integración.»

**Facturación e-CF.** Numeración automática, sin que nadie escriba números: prefactura `P-AAAA-000001`, venta `V-…`, factura `F-…`, nota de crédito `NC-…` y e-NCF simulado `E31/E32/E34`. Se emite con el total que la persona confirmó; si el recálculo difiere, revierte. La anulación emite una nota de crédito E34 vinculada. Hay recibo de ingreso en PDF, estado de cuenta, cuadre de caja, antigüedad de saldos y Formato 607. **Importante decirlo:** el proveedor fiscal es `EmisorEcfSimulado`; es una demostración, no homologación con la DGII.

**API REST con JWT.** HS256, 30 minutos de vigencia, con un esquema separado del de cookies. En cada solicitud se valida que el usuario siga activo y con el mismo rol. `POST /api/ventas` es **idempotente**: una `claveOperacion` hace que reintentar devuelva la misma venta (200) en lugar de duplicarla. Hoy la venta nace pendiente (202) y la factura se emite al autorizarla (sección 3.6). Errores como `application/problem+json`, CORS nombrado para la SPA y contrato en `docs/api/openapi.json`.

**Mensajería con RabbitMQ — el patrón Outbox:**

1. La venta y su evento `VentaRealizada` se guardan **en la misma transacción SQL**.
2. `PublicadorOutbox` lee las filas pendientes y publica con *publisher confirm*; recién entonces marca `PublicadoEn`.
3. Entrega **al menos una vez**: por eso los consumidores son idempotentes (`EventoId` único en `MensajeProcesado`).
4. Tres fallos seguidos cortan el pase; las filas quedan pendientes.
5. El **Worker** hace ACK/NACK manual: errores transitorios van a cola de reintento (3 intentos, TTL de 5 s) y, agotados, a la **DLQ**. Actualiza el resumen diario, audita y genera el recibo como `.eml` (no manda SMTP real).

> «La razón del outbox: evita una transacción distribuida entre SQL Server y RabbitMQ. Si el broker cae, la venta no se pierde; si la base hace rollback, no queda un evento huérfano.»

**SPA original:** catálogo con búsqueda y carrito, detalle de producto, nueva venta, listado y detalle de factura con descarga de PDF. El JWT vive **solo en memoria** (no en `localStorage`).

---

## 3. Lo nuevo (8:00 – 13:00)

> «Ahora lo que cambió en las últimas ramas. Son cuatro cosas, más los controles que pidió el cliente al final.»

### 3.1 NUEVO — Altas de clientes y productos por la API (8:00 – 9:00)

*(Rama `lucid-franklin`, 01–02/12)*

- `POST /api/clientes` y `POST /api/productos`, más `GET /api/categorias` para alimentar el alta de productos.
- Usan **los mismos servicios** que los formularios MVC (`CrearAsync` devuelve un `ResultadoCreacion` con el id o el motivo del rechazo).
- Códigos: **201** con `Location`, **400** datos inválidos, **403** sin permiso, **409** duplicado (documento, email o SKU), **422** categoría no disponible o precio menor que costo. Un alta simultánea que choca con el índice único responde 409, no 500.
- Un bug real que salió: crear un producto con categoría inexistente terminaba en 500 por clave foránea. Ahora responde «La categoría no existe o está inactiva», también en el formulario MVC.

### 3.2 NUEVO — Altas en la SPA (9:00 – 10:00)

- Pantallas `/clientes/nuevo` y `/productos/nuevo`; aparecen solo con `Clientes.Crear`, o con `Productos.Crear` y `Categorias.Ver`.
- Validación de forma en el navegador (`altas/validacion.ts`); el dígito verificador y los duplicados los decide el servidor, y un 400 se pinta junto a su campo.
- Límite honesto: la SPA solo **registra**; editar y desactivar sigue en la Web MVC (haría falta `PUT` con control de concurrencia).

### 3.3 NUEVO — Identidad visual única (10:00 – 11:00)

- La Web MVC adoptó la estética de la SPA: misma marca «N», paleta, cabecera oscura con degradado, menú horizontal y pie.
- Se enlazan entre sí: la Web muestra «Punto de venta» (config `Spa:Url`) y la SPA muestra «Sistema completo».
- Siguen siendo **dos aplicaciones a propósito**: la rúbrica pide un cliente independiente que consuma la API. El usuario ve un solo sistema.
- `Directory.Build.props` ahora agrega `net10.0` solo si MSBuild es 18+ **y** el SDK es 10+ (antes Visual Studio 2026 con SDK 8 fallaba con NETSDK1045).

### 3.4 NUEVO — Login único Web → SPA (11:00 – 13:00)

> «Este es el cambio técnicamente más interesante. La SPA **ya no tiene formulario de contraseña**; usa el login de la Web, con un flujo de código de autorización y PKCE.»

Paso a paso:

1. La SPA sin sesión genera un `state` y un verificador PKCE aleatorios y manda al navegador a `GET /Account/AutorizarSpa?state=…&desafio=…` (desafío = SHA-256 del verificador).
2. La Web usa su cookie (o muestra su login) y responde `302` a `https://localhost:5173/sso#codigo=…&state=…`.
3. `Sso.tsx` borra el fragmento, valida el `state` y canjea el código en `POST /api/auth/intercambio` con el verificador. Responde lo mismo que `/api/auth/token`.
4. El JWT queda en memoria. Recargar la SPA repite el viaje y la recupera sin pedir clave.
5. **Cerrar sesión** en la SPA descarta el token y abre `GET /Account/Logout`, que solo confirma; el `POST` con antifalsificación cierra la cookie.

**Decisiones que vale la pena explicar:**

| Decisión | Por qué |
|---|---|
| El código viaja en el fragmento `#` | No llega al servidor de la SPA ni al `Referer`. |
| PKCE S256 + `state` | Un código interceptado no sirve sin el verificador; el `state` impide inyectar el código de otra persona. |
| Código de un solo uso, 60 s, guardado como SHA-256 | Se retira al primer intento aunque falle; comparación en tiempo constante; máximo 10 000 pendientes. |
| `form-action` de la CSP admite el origen de la SPA | El `POST` del login termina en un `302` hacia `/sso` y el navegador aplica esa directiva a la redirección. |
| `GET /Account/Logout` solo confirma | Un GET que cerrara sesión permitiría CSRF. |
| `POST /api/auth/token` se mantiene | Swagger, Postman/Newman y clientes sin navegador. |

**Límites que hay que decir:** los códigos pendientes viven en memoria (con varias instancias haría falta Redis o la base); cerrar sesión en la Web no revoca un JWT ya emitido en otra pestaña (hasta 30 min, aunque la API rechaza usuarios desactivados o con rol cambiado).

### 3.5 NUEVO — Pruebas y documentación (complemento)

- Colección Postman/Newman ampliada: **38 solicitudes, 56 aserciones, 0 fallidas**, incluida la carpeta «6. Login único Web → SPA» (con la sección 3.6 pasó a 47 y 67).
- Pruebas nuevas TC220–TC238 (altas por API, código de acceso, login único, layout).
- Suite completa: **849/857 en net8.0 y net10.0** (las 8 omitidas necesitan RabbitMQ), SPA con Vitest **89/89** y Playwright **2/2**.
- Se actualizaron README, `docs/10`, `docs/11`, instrucciones de apertura, OpenAPI y los entregables.

### 3.6 NUEVO — Ventas con autorización, existencias ocultas y cuadre aprobado (pedido del cliente, 03/12/2026)

> «El cliente pidió dos controles: que el punto de venta no muestre cuánta mercancía hay y que ninguna venta salga sin que otra persona la apruebe.»

- **Existencias ocultas:** el Vendedor ya no tiene `Inventario.Ver`. La API omite `stock` y `stockMinimo` para él y la Web y la SPA muestran solo **Disponible/Agotado**. El filtro «Bajo mínimo» exige ese permiso (403 sin él).
- **Cuatro ojos en cada venta:** toda venta queda **pendiente** (`POST /api/ventas` responde **202**, número `P-…`, sin factura y sin tocar el inventario). Un Supervisor o Administrador **distinto** de quien vendió la autoriza —recién ahí se descuenta el stock y se emite la factura— o la rechaza con motivo. Nadie autoriza su propia venta (403 `AutorizacionNoPermitida`) y autorizar dos veces da 409.
- **Cuadre de caja aprobado:** la venta de contado cuenta en la caja de **quien la vendió**. Ese cajero envía su cuadre del día (efectivo, vouchers y transferencias contados) y un Supervisor o Administrador distinto lo aprueba o lo rechaza; si la caja cambió después del envío, no se aprueba.
- Migraciones `V33_AutorizacionVentas` y `V34_CierresCaja`; Newman **47 solicitudes, 67 aserciones, 0 fallidas**; pruebas TC241–TC262.

**[Mostrar]** el catálogo como vendedor (sin cantidades), la bandeja «Por autorizar» como supervisor y **Facturación → Cuadres por aprobar**.

---

## 4. Recorrido de demostración sugerido (13:00 – 15:00)

1. Abrir la SPA sin sesión → redirige al login de la Web → entrar → aterriza en el catálogo.
2. «Nuevo cliente»: crearlo (201) y repetirlo (409 `Duplicado` explicado en lenguaje de negocio).
3. Como vendedor: catálogo (solo Disponible/Agotado) → carrito → nueva venta → queda **pendiente**. Como supervisor: «Por autorizar» → **Autorizar** → factura → **Descargar PDF**.
4. «Sistema completo» y «Punto de venta»: saltar entre apps **sin** volver a pedir clave.
5. `docker compose ps` y la pantalla `/Mensajería` para mostrar el outbox y el Worker.
6. Cerrar sesión desde la SPA → confirmación en la Web.

---

## 5. Cierre (15:00 – 16:00)

> «En resumen: una sola lógica de negocio, tres puertas de entrada —formularios MVC, API REST y SPA—, seguridad por roles y permisos aplicada siempre en el servidor, y un flujo de eventos durable que no pierde ventas aunque el broker falle. Lo último que hicimos fue completar la API con altas, dar una identidad visual única, unificar el login con PKCE y, a pedido del cliente, ocultar las existencias al vendedor y exigir que otra persona autorice cada venta y apruebe cada cuadre de caja. Lo que queda abierto, y lo decimos con claridad: editar y desactivar desde la SPA, un almacén compartido para los códigos de acceso y la revocación de tokens por `jti`. La facturación es simulada; no hay homologación con la DGII.»

---

## Anexo — Preguntas probables y respuestas cortas

- **¿Por qué dos aplicaciones y no una?** Para cumplir con un cliente independiente que solo consume la API; el login único y la marca común hacen que se perciban como una.
- **¿Por qué outbox y no publicar directo?** Para no depender de una transacción distribuida; se acepta entrega «al menos una vez» y se compensa con idempotencia.
- **¿Qué pasa si RabbitMQ se cae?** La venta se confirma igual; los eventos quedan pendientes en el outbox y se publican después.
- **¿Qué evita una venta duplicada si se corta la red?** La `claveOperacion`: el reintento devuelve la venta existente.
- **¿Y si dos supervisores autorizan la misma venta a la vez?** El `UPDATE` es condicional al estado Pendiente: uno gana y el otro recibe 409; el inventario se descuenta una sola vez.
- **¿Por qué el token en memoria?** Un script no puede leerlo del almacenamiento; la recarga lo recupera con el login único.
- **¿La facturación es real?** No: `EmisorEcfSimulado`; los estados «Aceptado» no acreditan recepción de la DGII.

## Anexo — Detalle a corregir en la documentación

`docs/03_DISEÑO_ARQUITECTURA.md` todavía describe **cinco proyectos** y la solución `NovaTech.slnx`; hoy son **siete** (se sumaron `Mensajeria` y `Worker`) y la solución en la raíz es `NovaTech.sln`. Conviene actualizarlo si ese documento se entrega.
