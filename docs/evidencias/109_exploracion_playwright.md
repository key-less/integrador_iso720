# Exploración con Playwright — SPA y API reales

Fecha: 2026-11-27. Navegador: Microsoft Edge mediante Playwright CLI. SPA: `https://localhost:5173`; Web/API: `https://localhost:7180`; base: `NovaTechDb` en `(localdb)\MSSQLLocalDB`. El certificado local autofirmado se aceptó únicamente en el contexto de prueba de Playwright. RabbitMQ estaba saludable; el Worker no se inició.

| Recorrido | Resultado observado |
|---|---|
| Login | El administrador inició sesión con la API real y llegó a `/catalogo`. |
| Catálogo y búsqueda | La búsqueda `Dell` mostró tres productos; el detalle de Laptop Dell Latitude 5420 mostró precio RD$1,200.00 y existencia 46 antes de la venta. |
| Carrito y venta | Se añadió una unidad, se seleccionó Juan Perez y se emitió la venta V-2026-000045 por RD$1,416.00. La SPA abrió la factura F-2026-000045 y mostró e-NCF E320000000001, pagada y DGII aceptado. **Este paso escribió en la base de demostración.** |
| PDF | Playwright descargó `F-2026-000045_E320000000001.pdf`; el archivo tenía 73,635 bytes y firma `%PDF`. |
| Facturas y 404 | La factura apareció en «Emitidas en esta sesión». Abrir `/facturas/999999` mostró el mensaje de no encontrado; la única entrada de consola de nivel error fue el 404 esperado de esa petición. |
| Móvil | A 390 × 844 px, el detalle y la lista de facturas mantuvieron `document.documentElement.scrollWidth` en 390 px. [Captura de la factura móvil](108_factura_movil_playwright.png). |
| Sesión | Al recargar, la SPA volvió a `/login`, como indica su política de token en memoria. |

Hallazgo corregido: el contador accesible decía «1 artículos en el carrito». Se añadió una aserción a `e2e/smoke.spec.ts`, se observó el fallo y se corrigió `Layout.tsx` para usar singular o plural. Después pasaron Playwright 2/2, Vitest 65/65 y build/typecheck.

Esta exploración se ejecutó sobre el sistema real. La suite Playwright versionada usa API interceptada para que sus pruebas sean repetibles y no escriban en `NovaTechDb`.
