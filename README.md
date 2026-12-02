# NovaTech Solutions · Sistema de Gestión Empresarial Integrado

**Proyecto Integrador ISO-720** · Desarrollo de Software con Tecnologías Propietarias y Open Source II · Universidad APEC (UNAPEC)

> ### ▶️ ¿Primera vez abriendo el proyecto?
> Sigue **[`docs/INSTRUCCIONES_APERTURA.md`](docs/INSTRUCCIONES_APERTURA.md)**: requisitos, instalación, credenciales y solución de problemas.
> Abre **`NovaTech.sln`** (en la raíz). Funciona en Visual Studio 2022 (.NET 8) y 2026 (.NET 10).

---

## Qué es

NovaTech moderniza la gestión de clientes, productos, inventario, ventas, **facturación electrónica (e-CF)** y cuentas
por cobrar de una empresa que trabajaba con procesos manuales y hojas de cálculo. El proyecto se entregó en tres partes
acumulativas, y las tres están terminadas:

| Parte | Unidades | Qué incluye | Documentación |
|---|---|---|---|
| **1** | I, II y III | Arquitectura N-Capas/MVC, MER, persistencia Code First con EF Core, CRUD y búsquedas multicriterio | [`docs/01`](docs/01_DEFINICION_PROBLEMA_Y_ALCANCE.md) a [`docs/07`](docs/07_MATRIZ_PRUEBAS_Y_ENTREGABLES.md) |
| **2** | IV, V y VI | Seguridad por roles y permisos, auditoría, reportería con PDF/Excel, venta transaccional, cobros y anulación | [`docs/08`](docs/08_PARTE2_SEGURIDAD_REPORTERIA_PROCESOS.md), [`docs/09`](docs/09_MATRIZ_PRUEBAS_PARTE2.md) |
| **3** | VII y VIII | API REST con JWT, OpenAPI y HTTPS; mensajería con RabbitMQ (outbox, reintentos, DLQ, idempotencia); Worker consumidor; SPA en React; facturación electrónica con e-NCF y notas de crédito | [`docs/10`](docs/10_PARTE3_API_MENSAJERIA_SPA.md), [`docs/11`](docs/11_MATRIZ_PRUEBAS_PARTE3.md) |

---

## Arquitectura

```text
 Navegador (Razor MVC) ─┐                          ┌─► SQL Server (EF Core, Code First)
                        ├─► NovaTech.Web ──────────┤
 SPA React (JWT) ───────┘   (MVC + API REST)       └─► Outbox ──► RabbitMQ ──► NovaTech.Worker
                                                                  (novatech.ventas)   (auditoría, resumen diario,
                                                                                       correos simulados .eml)
```

| Proyecto | Responsabilidad |
|---|---|
| `src/NovaTech.Domain` | Entidades, enums, permisos y la matriz rol → permisos |
| `src/NovaTech.Infrastructure` | `ApplicationDbContext`, configuraciones EF Core, migraciones y semillas |
| `src/NovaTech.Application` | Servicios y reglas de negocio (ventas, facturación e-CF, cartera, reportes) |
| `src/NovaTech.Web` | Pantallas MVC (Razor) y API REST (`/api`, JWT, Swagger) |
| `src/NovaTech.Mensajeria` | Eventos (`VentaRealizada`, `PagoRegistrado`), topología y publicador RabbitMQ |
| `src/NovaTech.Worker` | Consumidor con ACK/NACK manual, reintentos con TTL, DLQ e idempotencia |
| `src/NovaTech.Tests` | Pruebas unitarias, de integración (WebApplicationFactory) y con RabbitMQ real |
| `clients/novatech-spa` | Cliente React 18 + Vite + TypeScript que consume la API: catálogo, alta de clientes y productos, venta y factura |

### API REST

| Endpoint | Uso |
|---|---|
| `POST /api/auth/token` | Iniciar sesión y obtener el JWT |
| `GET /api/clientes`, `GET /api/clientes/{id}`, `POST /api/clientes` | Consultar y registrar clientes |
| `GET /api/productos`, `GET /api/productos/{id}`, `POST /api/productos` | Consultar y registrar productos |
| `GET /api/categorias` | Categorías activas (para el alta de productos) |
| `POST /api/ventas` | Registrar una venta y emitir su factura electrónica (idempotente) |
| `GET /api/facturas/{id}`, `GET /api/facturas/{id}/pdf` | Consultar la factura y descargar su PDF |

Contrato completo en Swagger (`https://localhost:7180/swagger`) y en [`docs/api/openapi.json`](docs/api/openapi.json).
La colección Postman está en [`docs/api/`](docs/api/).

---

## Arranque rápido

```powershell
# 1. Aplicación web (crea la base, migra y siembra datos de demostración en el primer arranque)
dotnet run --project src\NovaTech.Web --framework net8.0 --launch-profile https   # https://localhost:7180

# 2. Mensajería (opcional, Parte 3): RabbitMQ y el Worker
docker compose up -d
dotnet run --project src\NovaTech.Worker --framework net8.0

# 3. SPA (opcional, Parte 3)
npm install --prefix clients\novatech-spa
npm run dev --prefix clients\novatech-spa                                        # https://localhost:5173
```

Usuario administrador de desarrollo: `admin@novatech.com` / `NovaTech#2026`. Los detalles, los demás roles y los
problemas frecuentes están en [`docs/INSTRUCCIONES_APERTURA.md`](docs/INSTRUCCIONES_APERTURA.md).

---

## Pruebas

```powershell
./scripts/probar-todo.ps1 -ConRabbitMq   # .NET 8, .NET 10, SPA (build, Vitest, Playwright) con RabbitMQ real
```

| Suite | Resultado (2026-12-02) |
|---|---|
| .NET net8.0 y net10.0 | 829/829 en cada una, 0 omitidas |
| SPA: Vitest y Playwright | 87/87 y 2/2 |
| Newman (colección Postman contra la API) | 31 solicitudes, 40 aserciones, 0 fallidas |

Cada caso (TC-01 a TC227) está enlazado con su prueba en las matrices [`docs/07`](docs/07_MATRIZ_PRUEBAS_Y_ENTREGABLES.md),
[`docs/09`](docs/09_MATRIZ_PRUEBAS_PARTE2.md) y [`docs/11`](docs/11_MATRIZ_PRUEBAS_PARTE3.md).

---

## Stack

- **.NET 8 y .NET 10** (multi-target), C#, ASP.NET Core MVC + Web API, Entity Framework Core (Code First)
- **SQL Server** (LocalDB en desarrollo)
- **RabbitMQ 4** con Docker Compose, cliente `RabbitMQ.Client`
- **React 18 + Vite + TypeScript** para la SPA
- Bootstrap 5 en las vistas Razor, QuestPDF y ClosedXML para PDF y Excel
- xUnit, FluentAssertions, SQLite en memoria, Vitest, Playwright y Newman para las pruebas

---

## Entregables y equipo

Los informes técnicos, las presentaciones, los guiones de demostración y los repartos de la exposición de cada parte
están en [`docs/entregables/`](docs/entregables/). Se regeneran con los scripts de
[`docs/entregables/_generador/`](docs/entregables/_generador/README.md). Las capturas de evidencia están en
[`docs/evidencias/`](docs/evidencias/).

| Integrante | Rol |
|---|---|
| Yessel Encarnacion | Líder de proyecto |
| Saul Enrique | Back-end |
| Emmanuel Tejeda | Front-end |
| Jose Vasquez | Base de datos |
| Railinzon Amansio | Documentación |
| Kevin De Los Santos | Testing |

Los perfiles de cada rol están en [`docs/roles/`](docs/roles/README.md).
