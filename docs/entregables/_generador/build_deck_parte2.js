// Presentación de la Parte 2 (seguridad, reportería y procesos de negocio).
// Mismo estilo que build_deck.js (Parte 1); las capturas salen de docs/evidencias (60-93).
const pptxgen = require('pptxgenjs');
const fs = require('fs');
const path = require('path');

const EVID = path.resolve(__dirname, '../../evidencias').split(String.fromCharCode(92)).join('/') + '/';
const OUT = path.resolve(__dirname, '../Presentacion_Parte2_NovaTech_ISO720.pptx');

const C = { navy: '1F2A44', ink: '0F172A', light: 'F4F6FA', green: '198754', mint: 'D6EFE2', grey: '5B6475', line: 'D5DAE5', white: 'FFFFFF', red: 'C0392B' };
const F = 'Calibri', FH = 'Cambria';

function pngSize(f) { const b = fs.readFileSync(f); return { w: b.readUInt32BE(16), h: b.readUInt32BE(20) }; }
// imagen contenida en un recuadro (conserva proporción)
function fit(slide, file, x, y, w, h) {
  const s = pngSize(file); const k = Math.min(w / s.w, h / s.h);
  const iw = s.w * k, ih = s.h * k;
  slide.addImage({ path: file, x: x + (w - iw) / 2, y: y + (h - ih) / 2, w: iw, h: ih, shadow: { type: 'outer', color: '000000', opacity: 0.25, blur: 8, offset: 2, angle: 90 } });
}
const mkShadow = () => ({ type: 'outer', color: '000000', opacity: 0.12, blur: 6, offset: 2, angle: 90 });

const pres = new pptxgen();
pres.layout = 'LAYOUT_16x9'; // 10 x 5.625
pres.title = 'NovaTech Solutions, Proyecto Integrador ISO-720 (Parte 2)';
pres.author = 'Equipo NovaTech';

function title(slide, text, dark = false) {
  slide.addText(text, { x: 0.5, y: 0.3, w: 9, h: 0.7, fontFace: FH, fontSize: 28, bold: true, color: dark ? C.white : C.navy, margin: 0, isTextBox: true });
}
function badge(slide, n, x, y, d = 0.42, fill = C.green) {
  slide.addShape(pres.shapes.OVAL, { x, y, w: d, h: d, fill: { color: fill }, line: { color: fill } });
  slide.addText(String(n), { x, y, w: d, h: d, align: 'center', valign: 'middle', fontFace: F, fontSize: 13, bold: true, color: C.white, margin: 0, isTextBox: true });
}
function who(slide, text, dark = false) {
  slide.addText(text, { x: 0.5, y: 5.2, w: 9, h: 0.25, fontFace: F, fontSize: 10, color: dark ? 'AEB8CC' : C.grey, margin: 0, isTextBox: true });
}
function bullets(slide, items, x, y, w, h, size = 14, color = C.ink) {
  slide.addText(items.map((t, i) => {
    if (Array.isArray(t)) return [{ text: t[0] + ' ', options: { bold: true, color: C.navy, bullet: true } }, { text: t[1], options: { breakLine: i < items.length - 1 } }];
    return [{ text: t, options: { bullet: true, breakLine: i < items.length - 1 } }];
  }).flat(), { x, y, w, h, fontFace: F, fontSize: size, color, valign: 'top', paraSpaceAfter: 6, margin: 0, isTextBox: true });
}
const hdr = (t) => ({ text: t, options: { bold: true, color: C.white, fill: { color: C.navy }, fontSize: 10.5 } });
const cell = (t, extra = {}) => ({ text: t, options: { fontSize: 10.5, ...extra } });

// ---------- 1. Portada ----------
let s = pres.addSlide(); s.background = { color: C.navy };
s.addText('NovaTech Solutions', { x: 0.6, y: 0.9, w: 5.2, h: 0.9, fontFace: FH, fontSize: 40, bold: true, color: C.white, margin: 0, isTextBox: true });
s.addText('Seguridad, reportería y procesos de negocio\nProyecto Integrador, Parte 2', { x: 0.6, y: 1.85, w: 5.2, h: 0.9, fontFace: F, fontSize: 18, color: 'CADCFC', margin: 0, isTextBox: true });
s.addText([
  { text: 'Desarrollo de Software con Tecnología Open Source II (ISO-720)', options: { breakLine: true } },
  { text: 'Universidad APEC (UNAPEC)', options: { breakLine: true } },
  { text: 'Profesor: Arnaldo Abreu' },
], { x: 0.6, y: 3.0, w: 5.2, h: 0.9, fontFace: F, fontSize: 13, color: C.white, margin: 0, paraSpaceAfter: 4, isTextBox: true });
s.addText('Yessel Encarnacion · Emmanuel Tejeda · Saul Enrique\nJose Vasquez · Kevin De Los Santos · Railinzon Amansio', { x: 0.6, y: 4.3, w: 5.4, h: 0.7, fontFace: F, fontSize: 12, color: 'AEB8CC', margin: 0, isTextBox: true });
fit(s, EVID + '60_dashboard_parte2.png', 6.1, 1.2, 3.5, 3.1);
s.addNotes('Presenta: Yessel Encarnacion (líder). La Parte 1 dejó los datos y los CRUD; la Parte 2 convierte el sistema en una operación real: quién puede hacer qué, cómo se vende y factura sin inconsistencias y cómo la gerencia ve los resultados.');

// ---------- 2. Alcance ----------
s = pres.addSlide(); s.background = { color: C.light };
title(s, 'Alcance de la Parte 2');
const alcance = [
  ['Unidad IV · Seguridad', 'Bloqueo de cuenta, permisos por rol (RBAC), control por fila y por atributo, auditoría automática, encabezados y CSP.'],
  ['Unidad V · Reportería', 'Cuatro reportes con filtros, rupturas, subtotales y gráfico; exportación a PDF y Excel protegida.'],
  ['Unidad VI · Procesos', 'Venta transaccional con descuento atómico de inventario, factura con NCF, crédito y cobros.'],
];
alcance.forEach((t, i) => {
  const x = 0.5 + i * 3.05;
  s.addShape(pres.shapes.ROUNDED_RECTANGLE, { x, y: 1.3, w: 2.9, h: 3.2, fill: { color: C.white }, line: { color: C.line, width: 0.75 }, rectRadius: 0.08, shadow: mkShadow() });
  badge(s, i + 4, x + 0.2, 1.5, 0.5);
  s.addText(t[0], { x: x + 0.2, y: 2.1, w: 2.5, h: 0.5, fontFace: F, fontSize: 15, bold: true, color: C.navy, margin: 0, isTextBox: true });
  s.addText(t[1], { x: x + 0.2, y: 2.65, w: 2.5, h: 1.7, fontFace: F, fontSize: 12.5, color: C.grey, valign: 'top', margin: 0, isTextBox: true });
});
who(s, 'Presenta: Yessel Encarnacion (líder)');
s.addNotes('Presenta: Yessel. Las tres unidades del programa que cubre esta entrega. Detalle técnico en docs/08_PARTE2_SEGURIDAD_REPORTERIA_PROCESOS.md e Informe_Tecnico_Parte2.');

// ---------- 3. Autenticación ----------
s = pres.addSlide(); s.background = { color: C.white };
title(s, 'Autenticación y protección');
bullets(s, [
  ['Contraseñas:', 'PBKDF2-HMAC-SHA256 con 600 000 iteraciones y sal; nunca en claro.'],
  ['Bloqueo:', '5 intentos fallidos bloquean la cuenta 15 minutos; el administrador puede desbloquear o restablecer la clave.'],
  ['Mensaje único:', '"Email o contraseña incorrectos" exista o no el usuario, con el mismo tiempo de respuesta.'],
  ['Sesión:', 'cookie HttpOnly, Secure, SameSite=Strict; se revoca si el usuario se desactiva o cambia de rol.'],
  ['Aplicación:', 'HTTPS + HSTS, antiforgery global, CSP sin unsafe-inline, solo consultas parametrizadas (EF Core).'],
  ['Auditoría:', 'CreatedBy/ModifiedBy automáticos y tabla RegistrosAuditoria para ventas, cobros y exportaciones.'],
], 0.5, 1.2, 5.6, 3.9, 13);
fit(s, EVID + '86_vendedor_acceso_denegado_cxc.png', 6.3, 1.2, 3.3, 3.5);
who(s, 'Presenta: Saul Enrique (Back-End)');
s.addNotes('Presenta: Saul. Decisión: se mantuvo cookie + PBKDF2 en lugar de migrar a ASP.NET Core Identity; la Parte 2 no lo exige y migrar obligaba a reemplazar la tabla Usuarios. La captura muestra a un Vendedor que intenta abrir Cuentas por Cobrar por URL: el servidor lo rechaza aunque el menú ya no lo ofrezca.');

// ---------- 4. RBAC ----------
s = pres.addSlide(); s.background = { color: C.light };
title(s, 'Permisos por rol: tres niveles de control');
const niveles = [
  ['Rol / permiso', '[Authorize(Policy = Permisos.X)] en cada acción. La matriz vive en un solo archivo (MatrizPermisos).'],
  ['Fila (recurso)', 'Quien no tiene Ventas.VerTodas solo ve sus ventas y facturas; el filtro va dentro de la consulta (evita IDOR).'],
  ['Atributo', 'Descuento máximo por rol (30 / 20 / 10 %) y crédito según el estado del cliente.'],
];
niveles.forEach((t, i) => {
  const y = 1.2 + i * 1.25;
  s.addShape(pres.shapes.ROUNDED_RECTANGLE, { x: 0.5, y, w: 4.6, h: 1.1, fill: { color: C.white }, line: { color: C.line, width: 0.75 }, rectRadius: 0.08, shadow: mkShadow() });
  s.addText(t[0], { x: 0.7, y: y + 0.1, w: 4.2, h: 0.35, fontFace: F, fontSize: 14, bold: true, color: C.green, margin: 0, isTextBox: true });
  s.addText(t[1], { x: 0.7, y: y + 0.45, w: 4.2, h: 0.6, fontFace: F, fontSize: 11.5, color: C.grey, valign: 'top', margin: 0, isTextBox: true });
});
fit(s, EVID + '80_matriz_permisos.png', 5.3, 1.2, 4.3, 3.7);
who(s, 'Presenta: Saul Enrique (Back-End)');
s.addNotes('Presenta: Saul. Ocultar un botón es cortesía de interfaz; la seguridad real está en el servidor. La pantalla Administración > Roles y Permisos se genera desde la misma matriz que usa el servidor, así que no pueden contradecirse.');

// ---------- 5. Interfaz por rol ----------
s = pres.addSlide(); s.background = { color: C.white };
title(s, 'Cada rol ve solo lo suyo');
fit(s, EVID + '82_dashboard_vendedor.png', 0.5, 1.15, 4.4, 3.3);
fit(s, EVID + '83_dashboard_almacen.png', 5.1, 1.15, 4.4, 3.3);
s.addText('Vendedor: "Mis ventas del mes", sin cobros ni administración', { x: 0.5, y: 4.55, w: 4.4, h: 0.4, fontFace: F, fontSize: 11.5, color: C.grey, align: 'center', margin: 0, isTextBox: true });
s.addText('Almacén: inventario y alertas; sin clientes ni ventas', { x: 5.1, y: 4.55, w: 4.4, h: 0.4, fontFace: F, fontSize: 11.5, color: C.grey, align: 'center', margin: 0, isTextBox: true });
who(s, 'Presenta: Emmanuel Tejeda (Front-End)');
s.addNotes('Presenta: Emmanuel. El dashboard, el menú y los botones de Editar/Desactivar se muestran según el permiso. La prueba MenuPorRolTests (TC-46) verifica que ningún rol vea enlaces que terminen en Acceso denegado.');

// ---------- 6. Flujo de venta ----------
s = pres.addSlide(); s.background = { color: C.light };
title(s, 'Venta: todo o nada en una transacción');
const pasos = [
  'Clave de operación, cliente, productos y descuento del rol',
  'Totales con precios de la base de datos (nunca del formulario)',
  'Crédito: límite y sin cuentas vencidas',
  'UPDATE condicionado del inventario (disponible ≥ cantidad)',
  'Venta, detalle y factura F-AAAA-NNNNNN con NCF B01/B02',
  'Cuenta por cobrar si es a crédito',
  'Auditoría y commit; cualquier fallo revierte todo',
];
pasos.forEach((t, i) => {
  const y = 1.15 + i * 0.52;
  badge(s, i + 1, 0.5, y, 0.38);
  s.addText(t, { x: 1.0, y, w: 4.3, h: 0.38, fontFace: F, fontSize: 12, color: C.ink, valign: 'middle', margin: 0, isTextBox: true });
});
fit(s, EVID + '63_ventas_credito_completa.png', 5.5, 1.15, 4.1, 3.6);
who(s, 'Presenta: Saul Enrique (Back-End)');
s.addNotes('Presenta: Saul. VentaService.RegistrarAsync. El ITBIS (18 %) es configurable en Facturacion:TasaItbis. Los productos se procesan en orden de ID para evitar interbloqueos entre ventas simultáneas.');

// ---------- 7. Consistencia ----------
s = pres.addSlide(); s.background = { color: C.white };
title(s, 'Consistencia de datos');
const riesgos = [
  ['Factura sin inventario rebajado', 'Una sola transacción para venta, factura, cuenta, inventario y auditoría'],
  ['Inventario negativo', 'CHECK CantidadStock >= 0 + UPDATE condicionado'],
  ['Dos ventas por la última unidad', 'El UPDATE condicionado es atómico: solo una gana'],
  ['Doble clic o reintento', 'ClaveOperacion única: la segunda solicitud devuelve la misma venta'],
  ['Numeración duplicada', 'Índices únicos; ante colisión se revierte y reintenta (máx. 3)'],
  ['Cobro simultáneo', 'UPDATE condicionado al saldo'],
  ['Cuentas vencidas sin actualizar', 'ExecuteUpdate set-based al consultar, sin proceso nocturno'],
].map((r) => [cell(r[0], { bold: true }), cell(r[1])]);
s.addTable([[hdr('Riesgo'), hdr('Control')], ...riesgos], {
  x: 0.5, y: 1.15, w: 9, colW: [3.2, 5.8], rowH: 0.42, fontFace: F, color: C.ink,
  border: { type: 'solid', color: C.line, pt: 0.75 }, valign: 'middle',
});
who(s, 'Presenta: Jose Vasquez (Base de datos)');
s.addNotes('Presenta: Jose. No se usaron triggers: la auditoría necesita el usuario de la aplicación y un trigger escondería reglas de negocio. Las reglas de integridad declarativas (CHECK, UNIQUE, FK) sí están en la base. Migración: Parte2_SeguridadVentasAuditoria.');

// ---------- 8. Facturación y cobros ----------
s = pres.addSlide(); s.background = { color: C.light };
title(s, 'Facturación y cuentas por cobrar');
bullets(s, [
  'Contado: factura Pagada al momento.',
  'Crédito: factura Emitida y cuenta por cobrar con vencimiento (1 a 120 días).',
  'Pagos parciales o totales; al saldarse, la cuenta pasa a Saldada y la factura a Pagada.',
  'Estados Al día / Vencida calculados por fecha (hora de República Dominicana).',
  'Cada pago queda en la auditoría.',
], 0.5, 1.2, 3.9, 3.8, 13);
fit(s, EVID + '67_cuentas_por_cobrar.png', 4.6, 1.15, 5.0, 3.8);
who(s, 'Presenta: Jose Vasquez (Base de datos)');
s.addNotes('Presenta: Jose. Rol Facturación y Supervisor cobran; el Vendedor solo ve sus facturas. En la demo se registra un abono y después el saldo (captura 68).');

// ---------- 9. Bodega y anulación ----------
s = pres.addSlide(); s.background = { color: C.white };
title(s, 'Bodega y anulación de ventas');
bullets(s, [
  ['Entradas y salidas:', 'con cantidad y motivo; una salida no puede superar lo disponible.'],
  ['Trazabilidad:', 'Movimientos de Bodega muestra quién y cuándo, junto con ventas y anulaciones.'],
  ['Anular una venta:', 'venta y factura Anuladas, inventario devuelto y crédito liberado, en una transacción.'],
  ['Con cobros, no:', 'una venta con pagos registrados se rechaza; primero se resuelve el dinero.'],
  ['Permisos:', 'Almacén mueve inventario; solo Supervisor y Administrador anulan.'],
], 0.5, 1.2, 4.6, 3.8, 13);
fit(s, EVID + '88_inventario_movimientos_bodega.png', 5.3, 1.15, 4.3, 3.8);
who(s, 'Presenta: Jose Vasquez (Base de datos)');
s.addNotes('Presenta: Jose. Un producto nuevo nace con existencia 0: la entrada de bodega cierra ese ciclo. Se usa el mismo UPDATE condicionado de la venta. No se creó tabla nueva: RegistrosAuditoria ya guarda usuario, fecha, IP y detalle. Las notas de crédito quedan fuera de esta entrega.');

// ---------- 10. Reportes ----------
s = pres.addSlide(); s.background = { color: C.white };
title(s, 'Cuatro reportes, un mismo modelo');
const reps = [
  ['Ventas por período', 'Fechas, cliente, producto, vendedor, estado', 'Cliente, vendedor o mes'],
  ['Inventario disponible', 'Producto/SKU, categoría, existencia', 'Categoría (valor a costo)'],
  ['Productos más vendidos', 'Fechas, cliente, categoría, top N', 'Ranking con % del total'],
  ['Cuentas por cobrar', 'Emisión, cliente, producto, estado', 'Cliente y antigüedad'],
].map((r) => [cell(r[0], { bold: true }), cell(r[1]), cell(r[2])]);
s.addTable([[hdr('Reporte'), hdr('Filtros'), hdr('Ruptura / subtotales')], ...reps], {
  x: 0.5, y: 1.15, w: 5.2, colW: [1.6, 2.0, 1.6], rowH: 0.55, fontFace: F, color: C.ink,
  border: { type: 'solid', color: C.line, pt: 0.75 }, valign: 'middle',
});
s.addText('La pantalla, el PDF y el Excel salen del mismo objeto ReporteTabular: lo que se ve es lo que se exporta.', { x: 0.5, y: 4.15, w: 5.2, h: 0.8, fontFace: F, fontSize: 12, color: C.grey, valign: 'top', margin: 0, isTextBox: true });
fit(s, EVID + '76b_reporte_ventas_pantalla.png', 5.9, 1.15, 3.7, 3.8);
who(s, 'Presenta: Emmanuel Tejeda (Front-End)');
s.addNotes('Presenta: Emmanuel. Cada reporte muestra los filtros aplicados, quién lo generó y cuándo. El vendedor solo ve sus propias ventas en los reportes (alcance por fila).');

// ---------- 11. Exportación ----------
s = pres.addSlide(); s.background = { color: C.light };
title(s, 'Exportación segura a PDF y Excel');
bullets(s, [
  ['PDF (QuestPDF):', 'carta horizontal, encabezados repetidos, "Página x de y".'],
  ['Excel (ClosedXML):', 'números y fechas con su tipo, encabezado congelado.'],
  ['Permiso propio:', 'exportar (Reportes.Exportar) es distinto de ver y se valida en el servidor.'],
  ['Spreadsheet injection:', 'textos que empiezan con = + - @ se guardan como texto.'],
  ['Límites:', 'rango máximo de 366 días y 5 000 filas; cada exportación se audita.'],
], 0.5, 1.2, 5.0, 3.8, 13);
fit(s, EVID + '79_reporte_cuentas_por_cobrar.png', 5.7, 1.15, 3.9, 3.8);
who(s, 'Presenta: Railinzon Amansio (Documentación)');
s.addNotes('Presenta: Railinzon. Se descartó SSRS/Crystal: el reporte comparte autorización, validación y auditoría con la aplicación. Ejemplos exportados en docs/evidencias/85_reporte_ventas_exportado.pdf y .xlsx.');

// ---------- 12. Calidad ----------
s = pres.addSlide(); s.background = { color: C.navy };
title(s, 'Calidad verificada', true);
const stats = [['425', 'pruebas automatizadas\nen net8.0 y net10.0'], ['43', 'casos nuevos de la\nmatriz (TC-12 a TC-54)'], ['0', 'errores y advertencias\nal compilar'], ['0', 'paquetes NuGet con\nvulnerabilidades']];
stats.forEach((t, i) => {
  const x = 0.5 + i * 2.28;
  s.addShape(pres.shapes.ROUNDED_RECTANGLE, { x, y: 1.35, w: 2.1, h: 2.4, fill: { color: '2E3D63' }, line: { color: '2E3D63' }, rectRadius: 0.1 });
  s.addText(t[0], { x, y: 1.6, w: 2.1, h: 0.95, fontFace: FH, fontSize: 40, bold: true, color: '7FE0B0', align: 'center', valign: 'middle', margin: 0, isTextBox: true });
  s.addText(t[1], { x: x + 0.1, y: 2.65, w: 1.9, h: 0.9, fontFace: F, fontSize: 12, color: C.white, align: 'center', valign: 'top', margin: 0, isTextBox: true });
});
s.addText('Transacciones, concurrencia e idempotencia probadas sobre SQLite en memoria; flujos HTTP completos con WebApplicationFactory; recorrido manual de todas las pantallas con los cinco roles.', { x: 0.5, y: 4.05, w: 9, h: 0.8, fontFace: F, fontSize: 13, color: 'CADCFC', margin: 0, valign: 'top', isTextBox: true });
who(s, 'Presenta: Kevin De Los Santos (Testing)', true);
s.addNotes('Presenta: Kevin. Matriz completa en docs/09_MATRIZ_PRUEBAS_PARTE2.md. Comandos: dotnet test NovaTech.sln --framework net8.0. Se corrigió además una dependencia transitiva vulnerable (System.Security.Cryptography.Pkcs) en net10.0.');

// ---------- 13. Demo ----------
s = pres.addSlide(); s.background = { color: C.white };
title(s, 'Demostración en vivo');
const demo = [
  ['Vendedor', 'Menú reducido; /Facturacion/CuentasPorCobrar por URL → Acceso denegado'],
  ['Venta a crédito', 'Factura con NCF, inventario rebajado y cuenta por cobrar'],
  ['Sin existencia', 'Vender más de lo disponible: no cambia nada'],
  ['Supervisor', 'Cuatro reportes con filtros; exportar a PDF y Excel'],
  ['Facturación', 'Abono parcial y luego el saldo: cuenta Saldada'],
  ['Almacén', 'Entrada de bodega; se ve en Existencias y en Movimientos'],
  ['Anulación', 'Sin cobros: el inventario vuelve. Con cobros: se rechaza'],
  ['Bloqueo', 'Cinco contraseñas erróneas bloquean la cuenta'],
];
demo.forEach((t, i) => {
  const y = 1.15 + i * 0.49;
  badge(s, i + 1, 0.5, y, 0.4);
  s.addText([{ text: t[0] + '  ', options: { bold: true, color: C.navy } }, { text: t[1], options: { color: C.grey } }], { x: 1.1, y, w: 8.3, h: 0.4, fontFace: F, fontSize: 14, valign: 'middle', margin: 0, isTextBox: true });
});
who(s, 'Conduce: Kevin De Los Santos · datos de demostración con scripts/setup-dev.ps1 -DatosDemo');
s.addNotes('Antes de empezar: base con datos de demostración (unas 40 ventas en tres meses, cuentas vencidas y dos productos bajo el mínimo). Usuarios: supervisor@, vendedor@, almacen@, facturacion@novatech.com con la contraseña del entorno de desarrollo.');

// ---------- 14. Cierre ----------
s = pres.addSlide(); s.background = { color: C.navy };
title(s, 'Siguiente: Parte 3', true);
const next = ['Web APIs RESTful seguras con JWT', 'Mensajería empresarial para eventos de facturación y stock bajo (patrón Outbox)', 'Mejoras: historial de créditos, parámetros del sistema, notas de crédito y segundo factor'];
s.addText(next.map((t, i) => ({ text: t, options: { bullet: true, breakLine: i < next.length - 1 } })), { x: 0.5, y: 1.3, w: 9, h: 2.4, fontFace: F, fontSize: 16, color: C.white, valign: 'top', paraSpaceAfter: 10, margin: 0, isTextBox: true });
s.addText('Gracias. ¿Preguntas?', { x: 0.5, y: 3.9, w: 9, h: 0.8, fontFace: FH, fontSize: 32, bold: true, color: '7FE0B0', margin: 0, isTextBox: true });
who(s, 'Cierra: Yessel Encarnacion (líder)', true);
s.addNotes('Presenta: Yessel. Redirigir preguntas: seguridad y ventas a Saul, consistencia y base de datos a Jose, interfaz y reportes a Emmanuel, exportación y documentación a Railinzon, pruebas a Kevin.');

pres.writeFile({ fileName: OUT }).then((f) => console.log('OK', f));
