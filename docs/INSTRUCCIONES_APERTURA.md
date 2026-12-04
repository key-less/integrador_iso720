# Cómo abrir y ejecutar el Proyecto Integrador NovaTech

## Proyecto Integrador ISO-720 · NovaTech Solutions · Universidad APEC (UNAPEC)

Guía para cualquier integrante del equipo que vaya a abrir el proyecto por primera vez
en su propia máquina.

> **Por qué antes no te abría.** Se juntaron dos cosas:
>
> 1. La única solución del repositorio era `src/NovaTech.slnx`. El formato `.slnx` es el
>    nuevo formato XML de **Visual Studio 2026**; Visual Studio 2022 **no lo abre** (solo
>    desde 17.13 y detrás de una opción en vista previa). Además estaba en `src/`, no en la
>    raíz, así que era fácil no encontrarlo.
> 2. El proyecto apuntaba únicamente a `net10.0`, y **Visual Studio 2022 no puede compilar
>    `net10.0`** ni con el SDK de .NET 10 instalado.
>
> Las dos cosas ya están corregidas: ahora hay un `NovaTech.sln` en la raíz en formato
> clásico (lo abre cualquier Visual Studio desde 2017) y el proyecto compila tanto en
> **.NET 8** como en **.NET 10**. No necesitas cambiar de Visual Studio.

---

## 1. Qué necesitas instalar

Instala estos tres componentes **en este orden**. Si ya tienes alguno, sáltalo.

| # | Componente | Para qué sirve | Cómo instalarlo |
| :-- | :--- | :--- | :--- |
| 1 | **Visual Studio 2022** (17.8 o superior) con la carga de trabajo *Desarrollo web y ASP.NET* | Abrir y ejecutar la solución | [visualstudio.microsoft.com/es/downloads](https://visualstudio.microsoft.com/es/downloads/) — la edición **Community** es gratis |
| 2 | **SDK de .NET 8** | Compilar el proyecto | Viene incluido con la carga de trabajo del punto 1. Verifícalo en el paso 2. |
| 3 | **SQL Server Express LocalDB** | La base de datos local | Normalmente viene con Visual Studio (componente *SQL Server Express 2019 LocalDB*). Si falta: `winget install Microsoft.SQLServer.2022.Express` |

### Cómo confirmar que tienes la carga de trabajo correcta

Abre **Visual Studio Installer** → botón **Modificar** en tu Visual Studio 2022 → pestaña
**Cargas de trabajo** → marca **Desarrollo web y ASP.NET** → **Modificar**.

En la pestaña **Componentes individuales** de esa misma ventana, busca y marca también
**SQL Server Express 2019 LocalDB** si no está.

> **Opcional:** si prefieres trabajar con .NET 10 necesitas **Visual Studio 2026** (18.0 o
> superior). No es obligatorio — el proyecto funciona igual en Visual Studio 2022 con .NET 8.

---

## 2. Verifica que las herramientas respondan

Abre **PowerShell** (tecla Windows → escribe `powershell` → Enter) y ejecuta:

```powershell
dotnet --list-sdks
```

Debes ver al menos una línea que empiece con `8.` (por ejemplo `8.0.425`). Si el comando
no existe o no aparece ninguna versión 8, instala el SDK desde
[dotnet.microsoft.com/es-es/download/dotnet/8.0](https://dotnet.microsoft.com/es-es/download/dotnet/8.0).

```powershell
sqllocaldb info
```

Debe aparecer `MSSQLLocalDB`. Si el comando no existe, falta LocalDB (punto 3 de la tabla anterior).

---

## 3. Descarga el proyecto

```powershell
cd $HOME\source\repos
git clone <URL-DEL-REPOSITORIO> ISO720_Integrador
cd ISO720_Integrador
```

Pídele a Kevin la URL del repositorio si no la tienes. Si no usas Git, también puedes
descargar el `.zip` y descomprimirlo en una carpeta **sin acentos ni espacios** en la ruta.

---

## 4. No hay que preparar nada

No hace falta correr ningún script. La primera vez que arrancas la aplicación en Desarrollo,
ella misma crea la base de datos `NovaTechDb`, aplica las migraciones y siembra el
administrador, un usuario por rol y el historial de ventas de demostración. La primera compilación instala las dependencias del Punto de venta con npm y puede tardar más.

---

## 5. Abre el proyecto en Visual Studio

**Haz doble clic en el archivo `NovaTech.sln`** que está en la raíz del proyecto.

> Importante: abre el **archivo `NovaTech.sln`**, no la carpeta. Si abres la carpeta,
> Visual Studio la trata como "carpeta abierta" y no te deja ejecutar el proyecto.

En el **Explorador de soluciones** debes ver siete proyectos:

```text
NovaTech.sln
├── NovaTech.Domain           (entidades del dominio)
├── NovaTech.Infrastructure   (EF Core, migraciones)
├── NovaTech.Application      (servicios y reglas de negocio)
├── NovaTech.Mensajeria       (eventos y publicador RabbitMQ, Parte 3)
├── NovaTech.Web              (MVC y API REST)  ← proyecto de arranque
├── NovaTech.Worker           (consumidor de RabbitMQ, Parte 3)
└── NovaTech.Tests            (829 pruebas automatizadas)
```

Visual Studio inicia `NovaTech.Web` con el **Punto de venta** disponible en el mismo sitio. La compilación prepara el cliente con Node.js y npm.

### Proyecto de arranque

`NovaTech.Web` es el proyecto de inicio por defecto y debe aparecer en negrita. Si Visual
Studio dice *A project with an Output Type of Class Library cannot be started directly*, es
porque esa máquina recuerda otra selección en su carpeta local `.vs`: clic derecho en
**NovaTech.Web** → **Establecer como proyecto de inicio**.

### Selecciona el framework

Arriba, junto al botón verde de ejecutar, abre el desplegable y elige el perfil **https**.

Como el proyecto compila para dos frameworks, Visual Studio 2022 usará automáticamente
**net8.0** (es el único que entiende). No tienes que configurar nada.

---

## 6. Ejecuta la aplicación

Presiona **F5** (o el botón verde ▶ **https**).

La primera vez Visual Studio te pedirá **confiar en el certificado de desarrollo de
ASP.NET Core**. Acepta en los dos cuadros de diálogo que aparecen — sin esto el navegador
bloquea el sitio.

Se abrirá el navegador en `https://localhost:7180` mostrando la pantalla de inicio de sesión.

### Si prefieres la línea de comandos

```powershell
dotnet run --project src\NovaTech.Web --framework net8.0 --launch-profile https
```

---

## 7. Credenciales de administrador

```text
Usuario (correo): admin@novatech.com
Contraseña:       NovaTech#2026
```

Con esta cuenta entras con rol **Administrador**, que tiene todos los permisos. Desde la
Parte 2 cada rol ve solo los módulos y botones que su permiso autoriza (matriz en
**Administración → Roles y Permisos**).

### Cómo funcionan estas credenciales

- La contraseña está en `src/NovaTech.Web/appsettings.Development.json`. Ese archivo solo se
  carga en Desarrollo, y los sembradores solo corren en Desarrollo: en cualquier otro entorno
  estas credenciales no existen y hay que configurarlas con variables de entorno.
- Si quieres otra contraseña en tu máquina, usa *user-secrets*, que tienen prioridad sobre ese
  archivo (`dotnet user-secrets set "Seed:AdminPassword" "<clave>" --project src\NovaTech.Web`).
  El script opcional `scripts/setup-dev.ps1` hace lo mismo de forma guiada.
- `AdminSeeder` solo crea el administrador **si ese correo no existe todavía**. Cambiar la
  configuración después **no cambia** la contraseña de un administrador ya creado.

### Para reiniciar la base de datos

Si cambiaste una contraseña y ya no entra, o quieres regenerar el historial de ventas:

```powershell
dotnet ef database drop -f -p src\NovaTech.Infrastructure -s src\NovaTech.Web
```

Al volver a arrancar la aplicación, la base se crea de nuevo.

### Datos de demostración (Parte 2)

Para que los reportes y la demostración tengan datos, el sembrador `DatosDemoSeeder` crea un
usuario por rol, cuatro clientes más y un historial de unas 40 ventas de los últimos 90 días
(contado y crédito, con cobros completos, abonos parciales y cuentas vencidas), y deja dos
productos bajo el mínimo. Las ventas pasan por las mismas reglas de negocio que una venta real.

Viene activado en `appsettings.Development.json` (`DatosDemo:Habilitar`) y el historial solo se
genera en una base **sin ventas**.

| Correo | Rol |
|---|---|
| `supervisor@novatech.com` | Supervisor (autoriza o rechaza las ventas y los cuadres de caja de otros) |
| `vendedor@novatech.com`, `vendedora2@novatech.com` | Vendedor (registra ventas, cuadra su caja; no ve cantidades en existencia) |
| `almacen@novatech.com` | Almacén |
| `facturacion@novatech.com` | Facturación |

Todos usan la contraseña de `DatosDemo:PasswordUsuarios` (la misma del administrador).

> Esta contraseña es **solo para el entorno de desarrollo local** de cada integrante
> (LocalDB en tu propia máquina, sin acceso desde la red). No la reutilices en nada real.

---

## 8. Parte 3: API, mensajería y SPA

La aplicación web (secciones 5 y 6) funciona sola. Esta sección es para demostrar la Parte 3. Instala además:

| Componente | Para qué sirve | Cómo instalarlo |
| :--- | :--- | :--- |
| **Docker Desktop** | Levantar RabbitMQ | [docker.com/products/docker-desktop](https://www.docker.com/products/docker-desktop/) |
| **Node.js 22 LTS** (incluye npm) | Compilar el Punto de venta con NovaTech.Web | `winget install OpenJS.NodeJS.LTS` |
| **Newman** (opcional) | Correr la colección Postman desde la consola | `npm install -g newman` |

### API REST y Swagger

La API vive dentro de `NovaTech.Web`: no hay que arrancar nada más. Con la aplicación corriendo, abre
`https://localhost:7180/swagger`, pide un token con `POST /api/auth/token` (usuario y contraseña de la sección 7),
pulsa **Authorize** y pega el token. Desde ahí puedes probar todos los endpoints, incluido el alta de clientes y
productos (`POST /api/clientes`, `POST /api/productos`).

La API solo responde por **HTTPS**: una llamada por `http://localhost:5180/api/...` devuelve 400 a propósito,
para que el token no viaje en claro.

### RabbitMQ y el Worker

```powershell
docker compose up -d                                         # RabbitMQ; consola en http://localhost:15672 (novatech / novatech)
dotnet run --project src\NovaTech.Worker --framework net8.0   # en otra terminal; deja la Web corriendo
```

Cada venta o cobro deja un evento en el outbox, la Web lo publica en RabbitMQ y el Worker lo consume: registra la
auditoría, actualiza el resumen diario y escribe un correo simulado (`.eml`) en `src\NovaTech.Worker\App_Data\correos`.
Para demostrar reintentos, DLQ y duplicados, sigue `src/NovaTech.Worker/README.md`. Para apagar RabbitMQ:
`docker compose down`.

> Si RabbitMQ no está corriendo, la Web sigue funcionando: los eventos esperan en el outbox y se publican cuando el
> broker vuelve.

### Punto de venta (cliente React)

Con Node.js y npm en el PATH, arranca `NovaTech.Web` con **F5** y el perfil `https`. El primer build instala las dependencias
del cliente y lo compila. Selecciona **Punto de venta** en el menú de Gestión o abre `https://localhost:7180/punto-de-venta/entrar`.
El cliente usa el login de Gestión y su misma dirección HTTPS.

Para desarrollar el cliente con recarga en caliente, consulta el
[modo independiente](../clients/novatech-spa/README.md#desarrollo-independiente).

### Colección Postman

Importa `docs\api\NovaTech.postman_collection.json` y `docs\api\NovaTech.postman_environment.json` en Postman, o
córrela entera con `newman run docs\api\NovaTech.postman_collection.json -e docs\api\NovaTech.postman_environment.json --insecure`.
El script `scripts\demo-flujo-integral.ps1` hace lo mismo leyendo la contraseña desde tus user-secrets.
Paso a paso en Postman (importar, Runner, casos y evidencias): [`docs/12_PRUEBAS_API_POSTMAN.md`](12_PRUEBAS_API_POSTMAN.md).

---

## 9. Ejecuta las pruebas (opcional, para la defensa)

```powershell
dotnet test --framework net8.0
```

Deben pasar **829**. Sin RabbitMQ corriendo, ocho pruebas de mensajería real aparecen como **omitidas**; con
`docker compose up -d` pasan todas. Dentro de Visual Studio: menú **Prueba** → **Explorador de pruebas** →
**Ejecutar todas**.

Para correr todo lo de la defensa (.NET 8, .NET 10 si lo tienes, y las pruebas de la SPA) con RabbitMQ real:

```powershell
./scripts/probar-todo.ps1 -ConRabbitMq
```

---

## 10. Problemas frecuentes

| Síntoma | Causa | Solución |
| :--- | :--- | :--- |
| Visual Studio no muestra ningún proyecto | Abriste la carpeta, no el `.sln` | Cierra y haz doble clic en `NovaTech.sln` |
| `El SDK 'Microsoft.NET.Sdk.Web' no se encontró` | Falta la carga de trabajo de ASP.NET | Paso 1, componente 1 |
| `NETSDK1045: La versión actual del SDK no admite net10.0` | Visual Studio 2026 con `global.json` resolviendo el SDK 8, o Visual Studio 2022 forzando net10.0 | Actualiza el repositorio: `src/Directory.Build.props` solo agrega net10.0 si el SDK que se usa es 10 o superior. En la consola, usa `--framework net8.0` |
| El Punto de venta abre una dirección en el puerto 5173 | La Web conserva una configuración para el modo independiente | Retira el valor de `Spa:Url` de la configuración local y reinicia `NovaTech.Web` |
| `No se puede abrir la conexión con SQL Server` | LocalDB no está corriendo | `sqllocaldb start MSSQLLocalDB` |
| El navegador dice *La conexión no es privada* | No confiaste en el certificado de desarrollo | `dotnet dev-certs https --trust` y acepta |
| Login rechaza la contraseña correcta | El administrador se creó antes con otra clave | Sigue *Para reiniciar la base de datos* en la sección 7 |
| `Usuario administrador inicial no creado` en la consola | Faltan `Seed:AdminEmail` o `Seed:AdminPassword` | Revisa `appsettings.Development.json` y que el entorno sea `Development` |
| `A project with an Output Type of Class Library cannot be started directly` | Otro proyecto quedó como proyecto de inicio | Paso 5, *Proyecto de arranque* |
| `NovaTech.Tests (unloaded)` en el Explorador de soluciones | Se descargó en esa máquina | Clic derecho → **Recargar proyecto** |
| Error 403 al entrar a **Usuarios** | Entraste con un usuario que no es Administrador | Sal y entra con `admin@novatech.com` |
| `docker compose` dice que no encuentra el daemon | Docker Desktop no está abierto | Abre Docker Desktop y espera a que diga *Engine running* |
| El Worker no recibe eventos | RabbitMQ apagado, o la Web corre fuera de Desarrollo | `docker compose up -d`; `Mensajeria:Habilitada` solo está en `true` en `appsettings.Development.json` |
| La SPA dice *No se pudo conectar con la API* | La Web no corre o el navegador no aceptó su certificado | Arranca la Web y abre una vez `https://localhost:7180/swagger` para aceptar el certificado |
| `npm run dev` falla con *Port 5173 is in use* | Otra instancia de la SPA sigue abierta | Ciérrala: CORS solo permite exactamente el puerto 5173 |

---

## 11. Resumen rápido

```powershell
git clone <URL-DEL-REPOSITORIO> ISO720_Integrador
cd ISO720_Integrador
# doble clic en NovaTech.sln  →  F5
# login: admin@novatech.com / NovaTech#2026
```

---

## Anexo: compatibilidad de versiones

El proyecto compila para dos frameworks a la vez (`net8.0;net10.0`), configurado en
`src/Directory.Build.props`. `net10.0` se agrega solo si MSBuild es 18 o superior **y** el SDK resuelto es 10 o
superior; así Visual Studio 2026 no falla con NETSDK1045 cuando `global.json` le entrega el SDK 8. Cada entorno usa el
que puede:

| Tu entorno | Framework que usa | Estado |
| :--- | :--- | :--- |
| Visual Studio 2022 (17.8+) | `net8.0` | Compila y ejecuta |
| Visual Studio 2026 (18.0+) con el SDK 8 de `global.json` | `net8.0` | Compila y ejecuta |
| Visual Studio 2026 (18.0+) con el SDK 10 | `net10.0` y `net8.0` | Compila y ejecuta |
| VS Code / Rider / CLI con SDK 8 | `net8.0` | Compila y ejecuta |
| VS Code / Rider / CLI con SDK 10 | `net10.0` | Compila y ejecuta |

Las versiones de Entity Framework Core se resuelven por framework en
`src/Directory.Packages.props`, porque EF Core 10 solo soporta `net10.0` y EF Core 8 solo
hasta `net8.0`:

- `net8.0` → EF Core **8.0.11**
- `net10.0` → EF Core **10.0.12**

Todas las pruebas pasan en ambos frameworks (sección *Pruebas* del README). Las dos diferencias de API entre EF 8 y EF 10
están aisladas en `src/NovaTech.Tests/Helpers/QueryFilterCompat.cs` y en un bloque
`#if NET10_0_OR_GREATER` dentro de `src/NovaTech.Tests/Integracion/NovaTechWebFactory.cs`.

El archivo `global.json` fija `rollForward: major`: usa el SDK 8 si está instalado (Visual
Studio 2022 no puede cargar el SDK 10) y, si no lo está, el siguiente SDK disponible.

### Los dos archivos de solución

| Archivo | Formato | Quién lo abre |
| :--- | :--- | :--- |
| `NovaTech.sln` (raíz) | Clásico | Visual Studio 2017 a 2026, Rider, CLI — **usa este** |
| `src/NovaTech.slnx` | XML nuevo | Visual Studio 2026 y CLI únicamente |

Los dos contienen los mismos 5 proyectos. Se conserva el `.slnx` porque varios documentos
del proyecto lo referencian y porque funciona con el CLI.

### Advertencias esperadas al compilar en net8.0

Al aplicar migraciones sobre `net8.0` aparecen cuatro advertencias
`Microsoft.EntityFrameworkCore.Model.Validation[10622]` sobre `Cliente` y `Producto`:
tienen filtro global de *soft delete* y son el extremo requerido de una relación con
`Venta`, `DetalleVenta`, `Inventario` y `CuentaPorCobrar`, que a propósito **no** llevan
filtro (ver `docs/05` y `SoftDeleteQueryFilterTests`).

Es el comportamiento buscado —las tablas financieras conservan su historial aunque se
desactive el cliente o el producto— y es idéntico en los dos frameworks. EF Core 10
simplemente ya no emite el aviso. **No hay que corregir nada.**
