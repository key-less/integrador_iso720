# Pruebas de la API con Postman

Guía para ejecutar y documentar las pruebas de la API REST de NovaTech (Parte 3) desde la aplicación de escritorio
de Postman. La misma colección corre en consola con Newman (sección 8), que es como se generaron las evidencias
`docs/evidencias/100_`, `110_` y `120_newman_*.txt`.

| Archivo | Contenido |
| :--- | :--- |
| `docs/api/NovaTech.postman_collection.json` | Colección «NovaTech API - Parte 3»: 6 carpetas, 47 solicitudes, 67 aserciones |
| `docs/api/NovaTech.postman_environment.json` | Entorno «NovaTech API - Local»: URLs y usuarios de prueba |

Último resultado registrado (03/12/2026, Newman contra la Web real): **47 solicitudes, 67 aserciones, 0 fallidas** (`docs/evidencias/130_newman_autorizacion_ventas.txt`).

---

## 1. Qué se prueba y por qué con Postman

Las pruebas de integración en .NET (`NovaTech.Tests`) usan un servidor en memoria. Postman prueba la API **ya
desplegada**, por HTTPS real, como lo haría cualquier cliente externo. Así se comprueba el contrato HTTP completo:

- códigos de estado (200, 201, 202, 204, 302, 400, 401, 403, 404, 409, 422);
- formato de error `application/problem+json` (ProblemDetails) en vez de HTML o redirecciones;
- autorización por rol (administrador, supervisor, vendedor) y por propiedad de la factura;
- ventas con autorización de cuatro ojos: la venta queda pendiente y la autoriza o rechaza otra persona;
- el vendedor no recibe cantidades en existencia;
- idempotencia de las ventas con `claveOperacion`;
- cabeceras de seguridad: CORS, `Cache-Control: no-store`, rechazo de HTTP sin TLS;
- el login único Web → SPA con código de un solo uso y PKCE.

Cada solicitud trae un script de **Tests** (pestaña *Scripts → Post-response*) con sus aserciones `pm.test(...)`.
Postman las marca en verde o en rojo; no hay que comparar respuestas a mano.

## 2. Requisitos

1. **Postman** de escritorio (cualquier versión 10 u 11). La versión web no llega a `localhost`.
2. La Web corriendo en `https://localhost:7180`, con la base de datos sembrada
   (`docs/INSTRUCCIONES_APERTURA.md`, secciones 5 a 7):

   ```powershell
   dotnet run --project src\NovaTech.Web --framework net8.0 --launch-profile https
   ```

3. La contraseña del administrador que configuraste en user-secrets (`Seed:AdminPassword`, sección 7 de
   `INSTRUCCIONES_APERTURA.md`).

No hacen falta RabbitMQ, el Worker ni la SPA: la colección solo habla con la Web.

## 3. Preparar Postman (una sola vez)

### 3.1 Desactivar la verificación del certificado

El certificado de desarrollo de ASP.NET Core no lo emite una autoridad pública. Sin este paso todas las
solicitudes fallan con *SSL Error: self signed certificate*.

1. Engranaje ⚙ (arriba a la derecha) → **Settings** → pestaña **General**.
2. Apagar **SSL certificate verification**.

> Es el equivalente de `--insecure` en Newman. Úsalo solo contra `localhost`.

### 3.2 Importar la colección y el entorno

1. Botón **Import** (arriba a la izquierda).
2. Arrastrar los dos archivos de `docs\api\` a la ventana, o *files* → seleccionarlos.
3. Confirmar **Import**. Aparecen la colección **NovaTech API - Parte 3** (barra lateral *Collections*) y el
   entorno **NovaTech API - Local** (barra lateral *Environments*).

### 3.3 Activar el entorno y poner la contraseña

1. En el selector de entorno (arriba a la derecha, dice *No environment*) elegir **NovaTech API - Local**.
2. Abrir el entorno y revisar la columna **Current value** (en versiones recientes, *Local value*):

   | Variable | Valor esperado |
   | :--- | :--- |
   | `baseUrl` | `https://localhost:7180` |
   | `baseUrlHttp` | `http://localhost:5180` |
   | `adminEmail` / `vendedorEmail` / `supervisorEmail` | usuarios sembrados por la Web |
   | `adminPassword` | **la de tus user-secrets** (si no coincide, todo da 401) |
   | `vendedorPassword` / `supervisorPassword` | las del sembrado de desarrollo (`DatosDemo:PasswordUsuarios`) |

3. **Save** (Ctrl+S).

> El *Current/Local value* se queda en tu Postman y no se exporta. No guardes una contraseña real en el
> *Initial value* ni hagas commit del entorno con ella.

## 4. Cómo está armada la colección

Las solicitudes **dependen unas de otras**: los scripts guardan datos en variables de colección y las
siguientes las usan. Por eso se ejecuta **en orden**, de la carpeta 1 a la 6.

```text
1. Autenticación ──► accessToken, tokenVendedor, tokenSupervisor
2. Catálogo      ──► categoriaId, productoId, clienteId, docNuevo, skuNuevo
3. Ventas        ──► claveOperacion, ventaId, facturaId, ventaVendedorId
4. Facturas      (usa facturaId y los tokens)
5. Documentación y seguridad (independiente)
6. Login único   ──► antiforgery, ssoState, ssoVerificador, ssoDesafio, ssoCodigo
```

Los tokens viajan en la cabecera `Authorization: Bearer {{accessToken}}` (o `{{tokenVendedor}}`,
`{{tokenSupervisor}}`) de cada solicitud. Las variables se ven en la colección → pestaña **Variables**.

Toda venta queda **pendiente** (202) hasta que otra persona con `Ventas.Autorizar` la autoriza: por eso la carpeta 3
crea la venta con el administrador y la autoriza el supervisor. Nadie autoriza su propia venta.

## 5. Ejecutar toda la colección (Collection Runner)

1. Pasar el cursor sobre **NovaTech API - Parte 3** → **⋯** → **Run collection**.
2. En el Runner:
   - **Run manually**;
   - **Iterations:** `1`;
   - **Delay:** `0` ms;
   - dejar todas las solicitudes marcadas y en el orden original;
   - (opcional) **Persist responses for a session**, para ver cada respuesta después.
3. **Run NovaTech API - Parte 3**.
4. Resultado esperado: **47 solicitudes, 67 pruebas pasadas, 0 fallidas**. La pestaña **Failed** debe quedar en 0.

> En el plan gratuito, Postman limita la cantidad de corridas mensuales del Runner. Si se agotan, la sección 8
> (Newman) hace lo mismo sin límite.

### Volver a correrla

Espera **un minuto** entre corridas completas. `POST /api/auth/token` admite 5 intentos por minuto por cliente y la
carpeta 1 ya usa los 5; una segunda corrida inmediata recibe **429 Too Many Requests** y todo lo que depende de los
tokens falla en cascada. `POST /api/auth/intercambio` admite 10 por minuto.

## 6. Ejecutar una solicitud a mano

Sirve para la demostración en clase o para revisar un caso:

1. Si los tokens tienen más de 30 minutos, correr antes la carpeta **1. Autenticación** (⋯ → *Run folder*).
2. Abrir la solicitud, **Send**.
3. Ver el cuerpo en **Body**, las cabeceras en **Headers** y las aserciones en **Test Results**.

Los casos que necesitan datos previos: *Producto/Cliente por id* (correr antes los listados), *Crear … duplicado*
(antes el alta), *Reintento*, *Clave ajena* y las autorizaciones (antes *Venta pendiente de autorización*), los
rechazos (antes *Venta del vendedor*), toda la carpeta 4 (antes *Supervisor autoriza*) y la carpeta 6 completa, en orden.

## 7. Casos de prueba

### Carpeta 1. Autenticación — `POST /api/auth/token`

| # | Solicitud | Esperado | Qué valida |
| :-: | :--- | :-: | :--- |
| 1 | Token administrador | 200 | `tokenType` Bearer, expira en 1800 s, permisos del administrador |
| 2 | Token vendedor | 200 | rol `Vendedor` |
| 3 | Token supervisor | 200 | tiene `Ventas.Autorizar` |
| 4 | Login con clave incorrecta | 401 | ProblemDetails con «incorrectos», sin decir si el usuario existe |
| 5 | Login sin datos | 400 | errores de validación en `Email` y `Password` |

### Carpeta 2. Catálogo — categorías, productos y clientes

| # | Solicitud | Esperado | Qué valida |
| :-: | :--- | :-: | :--- |
| 6 | Listar categorías | 200 | lista no vacía con solo `id` y `nombre` |
| 7 | Listar productos (`pagina=1&tamanoPagina=5`) | 200 | paginado, hay productos y **no expone `costo`** |
| 8 | Producto por id | 200 | mismo id; el administrador ve `stock` |
| 9 | Producto para el vendedor, sin cantidades | 200 | solo `disponible`: **sin `stock` ni `stockMinimo`** |
| 10 | Listar clientes | 200 | paginado, hay clientes |
| 11 | Cliente por id | 200 | incluye `creditoDisponible` |
| 12 | Crear cliente | 201 | cabecera `Location`; crédito disponible = límite (10 000) |
| 13 | Crear cliente duplicado | 409 | código `Duplicado` |
| 14 | Crear producto | 201 | `Location`; respuesta sin `costo` y con stock 0 |
| 15 | Crear producto con rol vendedor | 403 | el vendedor no tiene `Productos.Crear` |

### Carpeta 3. Ventas — solicitud, autorización y rechazo

| # | Solicitud | Esperado | Qué valida |
| :-: | :--- | :-: | :--- |
| 16 | Venta pendiente de autorización | 202 | `Location` a la venta; `estado` Pendiente, número `P-…` y **sin factura** |
| 17 | Reintento con la misma clave | 200 | **idempotencia:** la misma venta, sin duplicar |
| 18 | Clave de otro usuario | 409 | código `Concurrencia`, sin revelar la venta ajena |
| 19 | Autorizar su propia venta | 403 | código `AutorizacionNoPermitida`: nadie autoriza su venta |
| 20 | El vendedor no autoriza | 403 | ProblemDetails por falta de permiso |
| 21 | Pendientes por autorizar | 200 | el supervisor ve la venta en `GET /api/ventas?estado=Pendiente` |
| 22 | El supervisor autoriza | 200 | factura `F-…` con e-NCF; recién aquí se descuenta el inventario |
| 23 | Autorizar otra vez | 409 | la venta ya no está pendiente |
| 24 | Venta del vendedor | 202 | pendiente |
| 25 | Rechazar sin motivo | 400 | error en el campo `Motivo` |
| 26 | Rechazar con motivo | 200 | `estado` Rechazada con el motivo |
| 27 | El vendedor ve el rechazo | 200 | motivo y quién la revisó |
| 28 | Sin stock | 422 | código `StockInsuficiente`, sin revelar cuánto hay |
| 29 | Solicitud incompleta | 400 | errores en `ClaveOperacion` y `Lineas` |
| 30 | Cliente inexistente | 422 | código `ClienteNoDisponible` |
| 31 | Sin token | 401 | ProblemDetails, **sin** redirección al login HTML |

### Carpeta 4. Facturas — `GET /api/facturas/{id}` y `/pdf`

| # | Solicitud | Esperado | Qué valida |
| :-: | :--- | :-: | :--- |
| 32 | Factura por id | 200 | líneas, e-NCF y comprobante con `estadoDgii = Aceptado` |
| 33 | Factura ajena para el vendedor | 404 | no revela que la factura existe |
| 34 | PDF de la factura | 200 | `application/pdf` de más de 1 KB |
| 35 | PDF de factura ajena | 404 | ProblemDetails |
| 36 | Factura inexistente (999999) | 404 | ProblemDetails con `status` 404 |

> Para ver el PDF en Postman: en la respuesta de la solicitud 34, **Save response → Save to a file**.

### Carpeta 5. Documentación y seguridad

| # | Solicitud | Esperado | Qué valida |
| :-: | :--- | :-: | :--- |
| 37 | Swagger JSON | 200 | OpenAPI 3, ruta `/api/ventas` y esquema de seguridad `Bearer` |
| 38 | CORS preflight desde la SPA | 204 | `Access-Control-Allow-Origin: https://localhost:5173` |
| 39 | CORS desde un origen ajeno | — | **sin** `Access-Control-Allow-Origin` |
| 40 | Ruta inexistente | 404 | ProblemDetails, no una página HTML |
| 41 | HTTP sin TLS (`baseUrlHttp`) | 400 | la API no responde por HTTP ni redirige: el token nunca viaja en claro |

### Carpeta 6. Login único Web → SPA

Reproduce lo que hace el navegador cuando el Punto de venta pide sesión a la Web. Las solicitudes 43 y 44 tienen
**Automatically follow redirects** apagado (pestaña *Settings* de la solicitud) para poder leer el `302`.

| # | Solicitud | Esperado | Qué valida |
| :-: | :--- | :-: | :--- |
| 42 | Formulario de login de la Web | 200 | extrae el token antifalsificación `__RequestVerificationToken` |
| 43 | Login en la Web | 302 a `/` | la Web abre la sesión por cookie (Postman la guarda sola) |
| 44 | Autorizar la SPA con PKCE | 302 a `/punto-de-venta/sso` | el código (43 caracteres) va en el **fragmento** `#`, no en la consulta; mismo `state`; `no-store` |
| 45 | Canje del código por JWT | 200 | Bearer del mismo usuario que entró a la Web; `no-store` |
| 46 | Código reutilizado | 401 | el código es de **un solo uso** |
| 47 | Canje sin datos | 400 | validación |

El script previo de la solicitud 44 genera el verificador PKCE y su desafío SHA-256 con `require('crypto-js')`,
igual que `auth/inicioSesionUnico.ts` de la SPA.

## 8. Alternativa por consola: Newman

Newman es el ejecutor de colecciones de Postman para la línea de comandos. Corre la misma colección y deja la
salida en texto, útil como evidencia.

```powershell
npm install -g newman
```

Con la contraseña tomada de user-secrets automáticamente (recomendado):

```powershell
./scripts/demo-flujo-integral.ps1
```

O directo, con un entorno exportado desde Postman que ya tenga la contraseña (no lo subas al repositorio):

```powershell
newman run docs\api\NovaTech.postman_collection.json -e <ruta al entorno exportado> --insecure
```

Para guardar la evidencia:

```powershell
newman run docs\api\NovaTech.postman_collection.json -e <entorno> --insecure --reporters cli,json --reporter-json-export docs\evidencias\newman_resultado.json
```

## 9. Evidencias para el informe

Capturas sugeridas desde Postman (guardarlas en `docs\evidencias\` siguiendo la numeración):

| Captura | Qué debe verse |
| :--- | :--- |
| `121_postman_coleccion.png` | La colección abierta con las 6 carpetas y el entorno activo |
| `122_postman_runner_resumen.png` | Runner terminado: 47 solicitudes, 67 pasadas, 0 fallidas |
| `123_postman_token.png` | Solicitud 1 con el cuerpo de respuesta y *Test Results* en verde (tapar el `accessToken`) |
| `124_postman_venta_pendiente.png` | Solicitud 16: 202 con `estado: Pendiente` y sin factura |
| `125_postman_autorizacion.png` | Solicitud 19 (403 `AutorizacionNoPermitida`) y 22 (200 con la factura) |
| `126_postman_error_problemdetails.png` | Solicitud 28 o 31: ProblemDetails y cabecera `application/problem+json` |
| `127_postman_login_unico.png` | Solicitud 44: `Location` con `/punto-de-venta/sso#codigo=…&state=…` |

Además, en el Runner: **Export Results** guarda el resultado en JSON.

> No muestres contraseñas ni tokens completos en las capturas. Oculta la columna de valores del entorno antes de
> capturar.

## 10. Problemas frecuentes

| Síntoma | Causa | Solución |
| :--- | :--- | :--- |
| *Could not get response* / *SSL Error* | Verificación SSL activa | Sección 3.1 |
| *Error: connect ECONNREFUSED 127.0.0.1:7180* | La Web no está corriendo o usa otro puerto | Arrancarla con el perfil `https` y revisar `baseUrl` |
| Todo falla desde la solicitud 1 con 401 | `adminPassword` no coincide con user-secrets | Sección 3.3 |
| 429 *Too Many Requests* en la carpeta 1 | Límite de 5 tokens por minuto | Esperar un minuto y volver a correr |
| `{{accessToken}}` aparece en rojo o la solicitud da 401 | No se corrió la carpeta 1, o el token venció (30 min) | Correr la carpeta 1 |
| Solicitud 21 o 22 da 401 | `supervisorPassword` incorrecta: no hay token de supervisor | Sección 3.3 |
| Solicitud 8, 11 o 32 da 404 | Se corrió suelta, sin la que guarda el id | Correr la carpeta en orden (sección 6) |
| Solicitud 43 da 200 en vez de 302 | Se activó *follow redirects* o la contraseña es incorrecta | Revisar la pestaña *Settings* de la solicitud y el entorno |
| Solicitud 44 da 302 al login, no a `/sso` | Postman no guardó la cookie de la Web | **Cookies** (debajo de *Send*) → permitir `localhost`; correr la carpeta 6 completa |
| Solicitud 38 sin `Access-Control-Allow-Origin` | La lista `OrigenesPermitidos` de CORS no incluye `https://localhost:5173` | Revisar `appsettings.json` / `appsettings.Development.json` de la Web |

## 11. Relación con la matriz de pruebas

La matriz `docs/11_MATRIZ_PRUEBAS_PARTE3.md` registra las corridas de Newman de esta colección. Los mismos
comportamientos están cubiertos además por pruebas de integración en `src/NovaTech.Tests`; Postman agrega la
verificación contra la Web real por HTTPS.
