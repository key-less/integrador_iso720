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

## 4. Prepara la base de datos y el usuario administrador

Desde la raíz del proyecto (la carpeta que contiene `NovaTech.sln`), ejecuta:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\setup-dev.ps1
```

El script te pedirá la contraseña del administrador **dos veces** (no se ve mientras
escribes, es normal). Escribe exactamente la contraseña compartida del equipo que está en
la sección 7 de este documento.

Después el script arranca LocalDB y crea la base de datos `NovaTechDb` con sus tablas y
datos de prueba. Al terminar debe decir `Listo.`

### Si el script falla

| Mensaje | Qué hacer |
| :--- | :--- |
| `No se encontró el SDK de .NET (dotnet)` | Falta el SDK. Vuelve al paso 1. |
| `SqlLocalDB no está instalado` | Falta LocalDB. Vuelve al paso 1, componente 3. |
| `Las contraseñas no coinciden` | Las escribiste distintas. Vuelve a intentar. |
| `Mínimo 8 caracteres con mayúsculas...` | Escribiste otra contraseña. Usa la de la sección 7. |
| `no se puede cargar porque la ejecución de scripts está deshabilitada` | Te faltó el `-ExecutionPolicy Bypass` del comando. |

---

## 5. Abre el proyecto en Visual Studio

**Haz doble clic en el archivo `NovaTech.sln`** que está en la raíz del proyecto.

> Importante: abre el **archivo `NovaTech.sln`**, no la carpeta. Si abres la carpeta,
> Visual Studio la trata como "carpeta abierta" y no te deja ejecutar el proyecto.

En el **Explorador de soluciones** debes ver cinco proyectos:

```text
NovaTech.sln
├── NovaTech.Domain           (entidades del dominio)
├── NovaTech.Infrastructure   (EF Core, migraciones)
├── NovaTech.Application      (servicios y reglas de negocio)
├── NovaTech.Web              (MVC: controladores y vistas)  ← proyecto de arranque
└── NovaTech.Tests            (331 pruebas automatizadas)
```

### Configura el proyecto de arranque

Clic derecho en **NovaTech.Web** → **Establecer como proyecto de inicio**. Debe quedar en negrita.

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

- La contraseña **no está guardada en el repositorio**. El script del paso 4 la guarda en
  el almacén de *user-secrets* de tu usuario de Windows
  (`%APPDATA%\Microsoft\UserSecrets\`), fuera de la carpeta del proyecto.
- El usuario administrador se crea **la primera vez que arrancas la aplicación**, no cuando
  corres el script. Si la pantalla de login rechaza la contraseña, revisa primero que la
  aplicación haya arrancado al menos una vez sin errores.
- `AdminSeeder` solo crea el administrador **si ese correo no existe todavía**. Cambiar el
  secreto después **no cambia** la contraseña de un administrador ya creado.

### Para reiniciar la contraseña del administrador

Si te equivocaste al escribirla en el paso 4:

```powershell
dotnet user-secrets set "Seed:AdminPassword" "NovaTech#2026" --project src\NovaTech.Web
dotnet ef database drop -f -p src\NovaTech.Infrastructure -s src\NovaTech.Web
dotnet run --project src\NovaTech.Web --framework net8.0 --launch-profile https
```

### Datos de demostración (Parte 2)

Para que los reportes y la demostración tengan datos, el sembrador `DatosDemoSeeder` crea un
usuario por rol, cuatro clientes más y un historial de unas 40 ventas de los últimos 90 días
(contado y crédito, con cobros completos, abonos parciales y cuentas vencidas), y deja dos
productos bajo el mínimo. Las ventas pasan por las mismas reglas de negocio que una venta real.

Se activa una sola vez, en una base **sin ventas**:

```powershell
./scripts/setup-dev.ps1 -DatosDemo
# o, a mano:
dotnet user-secrets set "DatosDemo:Habilitar" "true" --project src\NovaTech.Web
dotnet user-secrets set "DatosDemo:PasswordUsuarios" "NovaTech#2026" --project src\NovaTech.Web
```

| Correo | Rol |
|---|---|
| `supervisor@novatech.com` | Supervisor |
| `vendedor@novatech.com`, `vendedora2@novatech.com` | Vendedor |
| `almacen@novatech.com` | Almacén |
| `facturacion@novatech.com` | Facturación |

Todos usan la contraseña de `DatosDemo:PasswordUsuarios`. Para regenerar el historial, borra la
base (`dotnet ef database drop -f -p src\NovaTech.Infrastructure -s src\NovaTech.Web`) y vuelve
a arrancar la aplicación.

> Esta contraseña es **solo para el entorno de desarrollo local** de cada integrante
> (LocalDB en tu propia máquina, sin acceso desde la red). No la reutilices en nada real.

---

## 8. Ejecuta las pruebas (opcional, para la defensa)

```powershell
dotnet test --framework net8.0
```

Deben pasar **331 de 331**. Dentro de Visual Studio: menú **Prueba** → **Explorador de pruebas** → **Ejecutar todas**.

---

## 9. Problemas frecuentes

| Síntoma | Causa | Solución |
| :--- | :--- | :--- |
| Visual Studio no muestra ningún proyecto | Abriste la carpeta, no el `.sln` | Cierra y haz doble clic en `NovaTech.sln` |
| `El SDK 'Microsoft.NET.Sdk.Web' no se encontró` | Falta la carga de trabajo de ASP.NET | Paso 1, componente 1 |
| `NETSDK1045: La versión actual del SDK no admite net10.0` | Tu Visual Studio es 2022 y estás forzando net10.0 | Usa `--framework net8.0`, o quita net10.0 del desplegable |
| `No se puede abrir la conexión con SQL Server` | LocalDB no está corriendo | `sqllocaldb start MSSQLLocalDB` |
| El navegador dice *La conexión no es privada* | No confiaste en el certificado de desarrollo | `dotnet dev-certs https --trust` y acepta |
| Login rechaza la contraseña correcta | El administrador se creó antes con otra clave | Sigue *Para reiniciar la contraseña* en la sección 7 |
| `Usuario administrador inicial no creado` en la consola | Los user-secrets están vacíos | Repite el paso 4 |
| Error 403 al entrar a **Usuarios** | Entraste con un usuario que no es Administrador | Sal y entra con `admin@novatech.com` |

---

## 10. Resumen rápido

```powershell
git clone <URL-DEL-REPOSITORIO> ISO720_Integrador
cd ISO720_Integrador
powershell -ExecutionPolicy Bypass -File .\scripts\setup-dev.ps1   # contraseña: NovaTech#2026
# doble clic en NovaTech.sln  →  NovaTech.Web como proyecto de inicio  →  F5
# login: admin@novatech.com / NovaTech#2026
```

---

## Anexo: compatibilidad de versiones

El proyecto compila para dos frameworks a la vez (`net8.0;net10.0`), configurado en
`src/Directory.Build.props`. Cada entorno usa el que puede:

| Tu entorno | Framework que usa | Estado |
| :--- | :--- | :--- |
| Visual Studio 2022 (17.8+) | `net8.0` | Compila y ejecuta |
| Visual Studio 2026 (18.0+) | `net10.0` | Compila y ejecuta |
| VS Code / Rider / CLI con SDK 8 | `net8.0` | Compila y ejecuta |
| VS Code / Rider / CLI con SDK 10 | `net10.0` | Compila y ejecuta |

Las versiones de Entity Framework Core se resuelven por framework en
`src/Directory.Packages.props`, porque EF Core 10 solo soporta `net10.0` y EF Core 8 solo
hasta `net8.0`:

- `net8.0` → EF Core **8.0.11**
- `net10.0` → EF Core **10.0.12**

Las 331 pruebas pasan en ambos frameworks. Las dos diferencias de API entre EF 8 y EF 10
están aisladas en `src/NovaTech.Tests/Helpers/QueryFilterCompat.cs` y en un bloque
`#if NET10_0_OR_GREATER` dentro de `src/NovaTech.Tests/Integracion/NovaTechWebFactory.cs`.

El archivo `global.json` fija `rollForward: latestMajor`, de modo que cualquier SDK de .NET
8 o superior sirve para compilar.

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
