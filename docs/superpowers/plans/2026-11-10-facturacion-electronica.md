# Facturación con prefactura y e-CF — Plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Reestructurar la facturación de NovaTech: prefactura editable y borrable, vista previa, emisión como e-CF simulado (XML firmado, e-NCF serie E, QR), nota de crédito, registro de pagos, formato fiscal en pantalla y PDF, sin la columna `Reservado`, y con datos de demostración de una tienda de electrónicos.

**Architecture:** Una `Venta` en estado `Pendiente` es la prefactura; `EmisionService` la convierte en `Factura` + `ComprobanteElectronico` en una transacción y luego la envía a `IEmisorEcf` (implementación simulada). El motor e-CF (`Application/Ecf`) son funciones puras más un firmador con certificado inyectado. Spec: `docs/superpowers/specs/2026-11-10-facturacion-electronica-design.md`.

**Tech Stack:** ASP.NET Core MVC (net8.0 y net10.0), EF Core (SQL Server / SQLite en pruebas), xUnit + FluentAssertions, QuestPDF, `System.Security.Cryptography.Xml`, `QRCoder`.

## Global Constraints

- Build sin advertencias en net8.0 y net10.0; C# 12 (`LangVersion` fijado).
- No usar `Sum`/`OrderBy` sobre `decimal` en SQL: SQLite no lo admite; agregar en memoria.
- Consultas que navegan a `Cliente`/`Producto`/`Usuario` desde ventas o facturas usan `IgnoreQueryFilters()`.
- Enums guardados como texto. Mensajes de usuario en español.
- Todo acceso a prefacturas, facturas, notas, XML y PDF aplica `AlcanceDeVentas`.
- Las pruebas llevan primero (TDD): prueba que falla → implementación → verde.
- Formato DGII confirmado: código de seguridad = 6 primeros caracteres de `SignatureValue`; QR `https://ecf.dgii.gov.do/ecf/ConsultaTimbre?` y `https://fc.dgii.gov.do/eCF/ConsultaTimbreFC?`; umbral de resumen RD$250,000. Los PDF técnicos oficiales no se pudieron descargar (404); la estructura del XML y la firma (XMLDSig envuelta, RSA-SHA256) siguen el formato e-CF v1.0 conocido y deben contrastarse con el documento oficial antes de una certificación real.
- Sin commits hasta que el usuario lo pida; rama de trabajo `feature/v2.5-facturacion`.

---

### Task 1: Modelo de datos y migración

**Files:**
- Create: `Domain/Enums/{TipoEcf,EstadoDgii}.cs`, `Domain/Entities/{ComprobanteElectronico,SecuenciaComprobante,NotaCredito,DetalleNotaCredito,Pago}.cs`, sus `Infrastructure/Data/Configurations/*Configuration.cs`, migración `V25_FacturacionElectronica`
- Modify: `Venta` (+`MetodoPago`, `DiasCredito`, `RowVersion`), `Factura` (+`ComprobanteElectronicoId`), `EstadoFactura` (−`Vencida`), `Inventario` (−`CantidadReservada`, −`CantidadDisponible`), `ApplicationDbContext`, `DbInitializer`, y toda consulta que reste `CantidadReservada`
- Test: `Tests/Data/EsquemaSqlServerTests.cs`, `RestriccionesBaseDatosTests.cs`, `Seed/DbInitializerTests.cs`

**Interfaces — Produces:**
- `enum TipoEcf { CreditoFiscal = 31, Consumo = 32, NotaCredito = 34 }`
- `enum EstadoDgii { PendienteEnvio, EnProceso, Aceptado, AceptadoCondicional, Rechazado }`
- `ComprobanteElectronico { TipoEcf, ENcf, FechaVencimientoSecuencia, XmlFirmado, CodigoSeguridad, FechaFirma, EsResumen, EstadoDgii, TrackId, MensajeDgii, FechaRespuesta, FacturaId?, NotaCreditoId? }`
- `SecuenciaComprobante { TipoEcf, Desde, Hasta, Siguiente, FechaVencimiento }`
- `NotaCredito { FacturaId, NumeroNota, Motivo, Monto, MontoItbis, EsTotal, SaldoAFavor, Fecha, Detalles, Comprobantes }`, `DetalleNotaCredito { NotaCreditoId, DetalleVentaId, Cantidad, Importe }`
- `Pago { CuentaPorCobrarId, Fecha, Monto, MetodoPago, Referencia, UsuarioId }`

- [ ] Actualizar las pruebas de esquema (sin `CantidadReservada`; tablas y restricciones nuevas) y verlas fallar
- [ ] Entidades, configuraciones, `DbSet`s; quitar `Reservado` de servicios, DTOs, vistas y reportes
- [ ] `dotnet ef migrations add V25_FacturacionElectronica` (con relleno de `Ventas.MetodoPago` desde `Facturas`) y semilla de secuencias
- [ ] Suite en verde

### Task 2: Motor e-CF

**Files:**
- Create: `Application/Ecf/{DatosEcf,GeneradorXmlEcf,FirmadorXml,GeneradorQr,IEmisorEcf,EmisorEcfSimulado,IProveedorCertificado,ProveedorCertificadoArchivo,NumeracionEcf}.cs`, `Application/Options/{EcfOptions,EmisorOptions}.cs`
- Modify: `Directory.Packages.props`, `NovaTech.Application.csproj`
- Test: `Tests/Ecf/{GeneradorXmlEcfTests,FirmadorXmlTests,GeneradorQrTests,EmisorEcfSimuladoTests}.cs`

**Interfaces — Produces:**
- `record DatosEcf(TipoEcf Tipo, string ENcf, DateOnly VencimientoSecuencia, DatosEmisor Emisor, DatosComprador Comprador, DateOnly FechaEmision, int TipoPago, DateOnly? FechaLimitePago, IReadOnlyList<LineaEcf> Lineas, decimal MontoGravado, decimal TasaItbis, decimal TotalItbis, decimal MontoTotal, ReferenciaEcf? Referencia)`
- `static XDocument GeneradorXmlEcf.Generar(DatosEcf)`, `static XDocument GeneradorXmlEcf.GenerarResumen(DatosEcf, string codigoSeguridad)`
- `ResultadoFirma FirmadorXml.Firmar(XDocument, DateTime fechaFirmaLocal)` → `(string Xml, string CodigoSeguridad)`; `bool FirmadorXml.Verificar(string xml)`
- `string GeneradorQr.UrlConsulta(...)`, `string GeneradorQr.Svg(string url)`, `byte[] GeneradorQr.Png(string url)`
- `interface IEmisorEcf { Task<RespuestaDgii> EnviarAsync(SolicitudEnvio s); }`, `record RespuestaDgii(EstadoDgii Estado, string? TrackId, string Mensaje)`
- `interface IProveedorCertificado { X509Certificate2 Obtener(); }`

- [ ] Pruebas de XML (E31, E32, E34 con referencia, resumen), firma (verifica; alterado no verifica; código = 6 caracteres), QR (dos URL), simulador (acepta, firma inválida, totales, rechazo forzado)
- [ ] Implementación y verde

### Task 3: Prefactura y emisión

**Files:**
- Create: `Application/Services/{EmisionService,SecuenciaService}.cs`, `Application/Interfaces/IEmisionService.cs`
- Modify: `VentaService` + `IVentaService` (prefactura: guardar, actualizar, eliminar, listar, obtener para edición; `RegistrarAsync` = guardar + emitir en una transacción), `VentaDtos.cs`, `Permisos`, `MatrizPermisos`
- Test: `Tests/Services/{PrefacturaTests,EmisionTests,SecuenciaTests}.cs`; adaptar `VentaServiceTests`

**Interfaces — Produces:**
- `IVentaService`: `GuardarPrefacturaAsync(VentaCreateViewModel)`, `ActualizarPrefacturaAsync(int id, VentaCreateViewModel)`, `EliminarPrefacturaAsync(int id)`, `ObtenerPrefacturaParaEdicionAsync(int id)`, `ListarPrefacturasAsync(...)`, `RegistrarAsync(VentaCreateViewModel)`
- `IEmisionService`: `EmitirAsync(int ventaId)`, `ReenviarAsync(int comprobanteId)`, `ReemitirAsync(int facturaId)`
- `SecuenciaService.TomarAsync(TipoEcf) : Task<(string ENcf, DateTime Vencimiento)?>`
- Permisos `Facturacion.Emitir`, `Facturacion.NotaCredito`; se elimina `Ventas.Anular`

- [ ] Pruebas: guardar no toca inventario ni secuencia; editar; borrar; alcance; concurrencia; emisión E31/E32; existencia insuficiente revierte; doble emisión; secuencia agotada o vencida
- [ ] Implementación y verde

### Task 4: Pagos y nota de crédito

**Files:**
- Create: `Application/Services/NotaCreditoService.cs`, `Application/Interfaces/INotaCreditoService.cs`, `Application/DTOs/NotaCreditoDtos.cs`
- Modify: `FacturacionService.RegistrarPagoAsync` (inserta `Pago`), `PagoCuentaViewModel` (+`MetodoPago`, `Referencia`), `FacturaDetalleDto`
- Test: `Tests/Services/{NotaCreditoTests,PagosTests}.cs`; reescribir la parte de anulación de `InventarioYAnulacionTests`

**Interfaces — Produces:**
- `INotaCreditoService.EmitirAsync(NotaCreditoViewModel) : Task<ResultadoNota>`, `ListarAsync(pagina)`, `ObtenerAsync(id)`

- [ ] Pruebas: total, parcial, con cobros (saldo a favor), tope por factura, devolución de inventario, pago registrado
- [ ] Implementación y verde

### Task 5: Pantallas, representación impresa y PDF

**Files:**
- Create: `Web/Views/Facturacion/{Nueva,Prefacturas,VistaPrevia,NotaCredito,NotasCredito,NotaCreditoDetalle}.cshtml`, `Views/Shared/_DocumentoFiscal.cshtml`, `wwwroot/css/factura.css`, `Application/Services/ExportadorFactura.cs`, `Web/Models/DocumentoFiscalViewModel.cs`
- Modify: `FacturacionController`, `Views/Facturacion/{Index,Details,CuentasPorCobrar}.cshtml`, `_Layout.cshtml`, `Home/Index.cshtml`, `venta.js`, `Program.cs`, `appsettings*.json`
- Delete: `VentasController`, `Views/Ventas/*`
- Test: adaptar `Parte2IntegracionTests`, `OperacionesParte2Tests`, `MenuPorRolTests`; nuevo `Tests/Integracion/FacturacionElectronicaTests.cs`

- [ ] Pruebas HTTP: flujo prefactura → vista previa → emitir → detalle con e-NCF → PDF y XML; permisos por rol; `/Ventas/Create` da 404
- [ ] Implementación y verde

### Task 6: Datos de demostración realistas y cierre

**Files:**
- Modify: `DbInitializer` (catálogo de tienda de electrónicos con precios en RD$, idempotente por SKU), `DatosDemoSeeder` (clientes y usuarios verosímiles, prefacturas pendientes, notas de crédito), `docs/08`, `docs/09`, `docs/04`, `handoff.md`, `docs/script.sql`
- Test: `DbInitializerTests`, pruebas que dependan de SKU o precios de la semilla

- [ ] Ajustar pruebas de semilla, implementar, verde
- [ ] Verificación final: build net8.0 y net10.0 sin advertencias, `dotnet format --verify-no-changes`, suite completa, `dotnet list package --vulnerable`, arranque de la aplicación y recorrido manual del flujo, `graphify update .`
