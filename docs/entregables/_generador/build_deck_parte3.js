// Presentación de la Parte 3 (API REST, mensajería, Worker y SPA).
// Mismo estilo que build_deck_parte2.js; contenido de docs/10, docs/11 y Presentacion_Parte3_outline.md;
// capturas 100-108 de docs/evidencias.
const pptxgen = require('pptxgenjs');
const fs = require('fs');
const path = require('path');

const EVID = path.resolve(__dirname, '../../evidencias').split(String.fromCharCode(92)).join('/') + '/';
const OUT = path.resolve(__dirname, '../Presentacion_Parte3_NovaTech_ISO720.pptx');

const C = { navy: '1F2A44', ink: '0F172A', light: 'F4F6FA', green: '198754', mint: 'D6EFE2', grey: '5B6475', line: 'D5DAE5', white: 'FFFFFF', red: 'C0392B' };
const F = 'Calibri', FH = 'Cambria';

function pngSize(f) { const b = fs.readFileSync(f); return { w: b.readUInt32BE(16), h: b.readUInt32BE(20) }; }
function fit(slide, file, x, y, w, h) {
  const s = pngSize(file); const k = Math.min(w / s.w, h / s.h);
  const iw = s.w * k, ih = s.h * k;
  slide.addImage({ path: file, x: x + (w - iw) / 2, y: y + (h - ih) / 2, w: iw, h: ih, shadow: { type: 'outer', color: '000000', opacity: 0.25, blur: 8, offset: 2, angle: 90 } });
}
const mkShadow = () => ({ type: 'outer', color: '000000', opacity: 0.12, blur: 6, offset: 2, angle: 90 });

const pres = new pptxgen();
pres.layout = 'LAYOUT_16x9'; // 10 x 5.625
pres.title = 'NovaTech Solutions, Proyecto Integrador ISO-720 (Parte 3)';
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
function card(slide, x, y, w, h, head, text, n) {
  slide.addShape(pres.shapes.ROUNDED_RECTANGLE, { x, y, w, h, fill: { color: C.white }, line: { color: C.line, width: 0.75 }, rectRadius: 0.08, shadow: mkShadow() });
  if (n !== undefined) badge(slide, n, x + 0.2, y + 0.2, 0.42);
  const top = n !== undefined ? y + 0.75 : y + 0.15;
  slide.addText(head, { x: x + 0.2, y: top, w: w - 0.4, h: 0.4, fontFace: F, fontSize: 14, bold: true, color: C.navy, margin: 0, isTextBox: true });
  slide.addText(text, { x: x + 0.2, y: top + 0.42, w: w - 0.4, h: h - (top - y) - 0.55, fontFace: F, fontSize: 11.5, color: C.grey, valign: 'top', margin: 0, isTextBox: true });
}

// ---------- 1. Portada ----------
let s = pres.addSlide(); s.background = { color: C.navy };
s.addText('NovaTech Solutions', { x: 0.6, y: 0.9, w: 5.2, h: 0.9, fontFace: FH, fontSize: 40, bold: true, color: C.white, margin: 0, isTextBox: true });
s.addText('Servicios web, mensajería e integración\nProyecto Integrador, Parte 3', { x: 0.6, y: 1.85, w: 5.2, h: 0.9, fontFace: F, fontSize: 18, color: 'CADCFC', margin: 0, isTextBox: true });
s.addText([
  { text: 'Desarrollo de Software con Tecnología Open Source II (ISO-720)', options: { breakLine: true } },
  { text: 'Universidad APEC (UNAPEC)', options: { breakLine: true } },
  { text: 'Profesor: Arnaldo Abreu' },
], { x: 0.6, y: 3.0, w: 5.2, h: 0.9, fontFace: F, fontSize: 13, color: C.white, margin: 0, paraSpaceAfter: 4, isTextBox: true });
s.addText('Yessel Encarnacion · Emmanuel Tejeda · Saul Enrique\nJose Vasquez · Kevin De Los Santos · Railinzon Amansio', { x: 0.6, y: 4.3, w: 5.4, h: 0.7, fontFace: F, fontSize: 12, color: 'AEB8CC', margin: 0, isTextBox: true });
fit(s, EVID + '101_catalogo_parte3.png', 6.1, 1.2, 3.5, 3.1);
s.addNotes('Presenta: Yessel Encarnacion (líder). La Parte 2 dejó la operación segura dentro de la Web; la Parte 3 la abre a otros sistemas: una API REST, eventos de negocio por RabbitMQ, un Worker que los procesa y una SPA que vende contra la API.');

// ---------- 2. Arquitectura ----------
s = pres.addSlide(); s.background = { color: C.light };
title(s, 'Cuatro piezas conectadas');
[
  ['API REST + JWT', 'NovaTech.Web/Api: token, clientes, productos, ventas y facturas. Los servicios de Application siguen siendo la autoridad.'],
  ['Outbox', 'La venta o el cobro y su evento se guardan en la misma transacción local; un publicador los envía a RabbitMQ.'],
  ['Worker', 'Consume VentaRealizada y PagoRegistrado con ACK manual, reintentos y DLQ; genera resumen, auditoría y recibos .eml.'],
  ['SPA React', 'clients/novatech-spa: login, catálogo, alta de clientes y productos, carrito, nueva venta, factura y PDF, por HTTPS contra la API.'],
].forEach((t, i) => card(s, 0.5 + i * 2.3, 1.25, 2.15, 2.9, t[0], t[1], i + 1));
who(s, 'Presenta: Yessel Encarnacion (líder)');
s.addNotes('Presenta: Yessel. Recorrido: el navegador pide un token, registra la venta por la API, la base guarda venta, factura y evento juntos; el publicador lo entrega a RabbitMQ y el Worker lo procesa. Detalle en docs/10_PARTE3_API_MENSAJERIA_SPA.md.');

// ---------- 3. API REST ----------
s = pres.addSlide(); s.background = { color: C.white };
title(s, 'API REST con JWT');
const rutas = [
  ['POST /api/auth/token', 'Token Bearer HS256, 30 min'],
  ['GET|POST /api/clientes', 'Consultar (con crédito) y registrar clientes'],
  ['GET|POST /api/productos', 'Consultar catálogo y registrar productos'],
  ['POST /api/ventas', 'Venta + factura en una transacción'],
  ['GET /api/facturas/{id}[/pdf]', 'Detalle y descarga del PDF'],
].map((r) => [cell(r[0], { bold: true, fontFace: 'Consolas' }), cell(r[1])]);
s.addTable([[hdr('Ruta'), hdr('Responsabilidad')], ...rutas], {
  x: 0.5, y: 1.2, w: 5.4, colW: [2.6, 2.8], rowH: 0.45, fontFace: F, color: C.ink,
  border: { type: 'solid', color: C.line, pt: 0.75 }, valign: 'middle',
});
bullets(s, [
  ['Autorización:', 'cada ruta exige su permiso (Ventas.Crear y Facturacion.Emitir, Clientes.Crear, Productos.Crear); el token se revalida contra la base.'],
  ['Idempotencia:', 'la misma claveOperacion devuelve 200 con la factura ya creada en vez de duplicarla (la primera vez, 201).'],
  ['Documentada:', 'OpenAPI en docs/api/openapi.json y Swagger en /swagger.'],
], 6.1, 1.2, 3.5, 3.8, 12);
who(s, 'Presenta: Saul Enrique (Back-End)');
s.addNotes('Presenta: Saul. El esquema JWT es independiente de la cookie del sitio MVC. El límite de solicitudes protege el endpoint de token. La API consulta el catálogo, registra clientes, productos y ventas, y entrega facturas; el alta pasa por los mismos servicios que los formularios MVC (TC220–TC226). Editar, desactivar y administrar se hace en la aplicación web.');

// ---------- 4. Errores y CORS ----------
s = pres.addSlide(); s.background = { color: C.light };
title(s, 'Errores coherentes y CORS');
const estados = [
  ['400 / 422', 'Validación / regla de negocio (existencia, crédito, descuento)'],
  ['401 / 429', 'Sin token válido / demasiados intentos de token'],
  ['409', 'Concurrencia con otra operación, o documento, email o SKU repetido'],
  ['404 / 405 / 415', 'Ruta, método o tipo de contenido no soportado'],
  ['503 / 500', 'Secuencia fiscal agotada / error de emisión'],
  ['204', 'Preflight OPTIONS en /api, sin token'],
].map((r) => [cell(r[0], { bold: true }), cell(r[1])]);
s.addTable([[hdr('Estado'), hdr('Significado')], ...estados], {
  x: 0.5, y: 1.2, w: 5.6, colW: [1.5, 4.1], rowH: 0.45, fontFace: F, color: C.ink,
  border: { type: 'solid', color: C.line, pt: 0.75 }, valign: 'middle',
});
bullets(s, [
  ['ProblemDetails:', 'todos los errores de /api salen como application/problem+json; nunca redirigen al login.'],
  ['CORS nombrada:', 'solo el origen HTTPS de la SPA, GET/POST, Authorization y Content-Type; expone Location.'],
  ['Pruebas:', 'TC204 y TC208–TC210, más la colección Newman.'],
], 6.3, 1.2, 3.3, 3.8, 12);
who(s, 'Presenta: Saul Enrique (Back-End)');
s.addNotes('Presenta: Saul. Antes, un MapFallback MVC respondía rutas de API con HTML; se reemplazó por un middleware posterior a Routing/CORS. MapeoErroresApi traduce el motivo de negocio a su estado HTTP.');

// ---------- 5. Outbox ----------
s = pres.addSlide(); s.background = { color: C.white };
title(s, 'Outbox: no perder eventos');
[
  'La venta (o el cobro) y su evento se guardan en la misma transacción local',
  'Un rollback no deja eventos huérfanos; si RabbitMQ cae, la venta sigue confirmada',
  'PublicadorOutbox envía en segundo plano y espera el publisher confirm',
  'Solo entonces marca PublicadoEn; si el broker falla, la fila sigue pendiente',
  'Tres fallos seguidos cortan el pase; el siguiente reintenta con backoff',
  'Entrega al menos una vez: el consumidor deduplica por EventoId',
].forEach((t, i) => {
  const y = 1.2 + i * 0.6;
  badge(s, i + 1, 0.5, y, 0.4);
  s.addText(t, { x: 1.1, y, w: 8.4, h: 0.4, fontFace: F, fontSize: 14, color: C.ink, valign: 'middle', margin: 0, isTextBox: true });
});
who(s, 'Presenta: Jose Vasquez (Base de datos)');
s.addNotes('Presenta: Jose. El outbox evita una transacción distribuida entre SQL Server y RabbitMQ. A cambio se acepta que un mensaje pueda llegar dos veces o en otro orden tras un fallo. Tablas MensajesSalida y MensajesProcesados; migraciones V30_Parte3 a V32_EmisorFactura. Pruebas TC70–TC81, TC76 y TC212.');

// ---------- 6. Worker ----------
s = pres.addSlide(); s.background = { color: C.light };
title(s, 'Worker: reintentos y DLQ');
[
  ['VentaRealizada', 'Actualiza el resumen diario de ventas y registra auditoría.'],
  ['PagoRegistrado', 'Relee el cobro en la base y genera el recibo como archivo .eml (sin SMTP).'],
  ['Transitorio', 'Copia a la cola de reintento: 3 reintentos con TTL de 5 s; luego DLQ.'],
  ['Permanente / poison', 'Directo a la DLQ, sin reintentos ni escrituras.'],
].forEach((t, i) => {
  const x = 0.5 + (i % 2) * 4.6, y = 1.3 + Math.floor(i / 2) * 1.5;
  card(s, x, y, 4.4, 1.3, t[0], t[1]);
});
who(s, 'Presenta: Saul Enrique (Back-End)');
s.addNotes('Presenta: Saul. El ACK llega después del commit; ante un error transitorio primero se deja la copia en reintento y luego se confirma el original. MensajeProcesado.EventoId es único: protege de duplicados normales y de dos entregas concurrentes. Ocho pruebas usan RabbitMQ real (TC114–TC118, TC120, TC121, TC203).');

// ---------- 7. SPA ----------
s = pres.addSlide(); s.background = { color: C.white };
title(s, 'SPA de ventas');
fit(s, EVID + '103_catalogo_carrito.png', 0.5, 1.15, 5.2, 3.8);
bullets(s, [
  ['Token en memoria:', 'nada en localStorage; recargar vuelve al login.'],
  ['Carrito:', 'total referencial en centavos; el servidor decide precio, descuento e ITBIS.'],
  ['Nueva venta:', 'clave de operación estable para reintentar sin duplicar.'],
  ['Altas:', 'clientes y productos con validación en pantalla; la API decide duplicados y reglas.'],
  ['Permisos:', 'el menú guía; la API valida cada solicitud.'],
], 5.9, 1.2, 3.7, 3.8, 13);
who(s, 'Presenta: Emmanuel Tejeda (Front-End)');
s.addNotes('Presenta: Emmanuel. React + Vite + TypeScript, por HTTPS en https://localhost:5173. Capturas 100 a 105, y 111 a 114 para el alta de clientes y productos (TC227 cubre GET /api/categorias). 87 pruebas Vitest y 2 de Playwright.');

// ---------- 8. Factura ----------
s = pres.addSlide(); s.background = { color: C.light };
title(s, 'Factura y PDF');
fit(s, EVID + '107_factura_detalle.png', 0.5, 1.15, 5.6, 3.8);
fit(s, EVID + '108_factura_movil_playwright.png', 6.3, 1.15, 1.6, 3.8);
s.addText('e-CF, estado DGII (simulado), saldo y descarga del PDF. La versión móvil no se desborda.', { x: 8.0, y: 1.2, w: 1.6, h: 3.7, fontFace: F, fontSize: 11.5, color: C.grey, valign: 'top', margin: 0, isTextBox: true });
who(s, 'Presenta: Emmanuel Tejeda (Front-End)');
s.addNotes('Presenta: Emmanuel. Una factura de contado pagada sin pagos de CxC cuadra con saldo cero (resumenCobro); las notas de crédito se muestran aparte. La descarga del PDF se verificó leyendo la firma %PDF del archivo.');

// ---------- 9. Revisión de facturación ----------
s = pres.addSlide(); s.background = { color: C.white };
title(s, 'Facturación: numeración y correcciones');
const nums = [
  ['Prefactura', 'P-AAAA-000001'], ['Venta', 'V-AAAA-000001'], ['Factura', 'F-AAAA-000001'],
  ['Nota de crédito', 'NC-AAAA-000001'], ['e-NCF simulado', 'E31 / E32 / E34 + 10 dígitos'],
].map((r) => [cell(r[0], { bold: true }), cell(r[1], { fontFace: 'Consolas' })]);
s.addTable([[hdr('Documento'), hdr('Número automático')], ...nums], {
  x: 0.5, y: 1.2, w: 4.4, colW: [1.7, 2.7], rowH: 0.45, fontFace: F, color: C.ink,
  border: { type: 'solid', color: C.line, pt: 0.75 }, valign: 'middle',
});
bullets(s, [
  ['Total confirmado:', 'si el precio cambió desde la vista previa, no se emite (TC216, TC217).'],
  ['E34 rechazado:', 'se reemite con e-NCF nuevo sin duplicar inventario ni crédito (TC218).'],
  ['Anular / devolver:', 'acciones separadas, cada una con su confirmación (TC49).'],
  ['Parámetros del sistema:', 'consulta de solo lectura para el Administrador (TC214).'],
], 5.1, 1.2, 4.5, 3.8, 12.5);
who(s, 'Presenta: Railinzon Amansio (Documentación)');
s.addNotes('Presenta: Railinzon. Ningún formulario pide escribir números; cada prefijo tiene su contador y el año es el de emisión en hora dominicana. El emisor fiscal es simulado (EmisorEcfSimulado): «Aceptado» no significa recepción por la DGII real.');

// ---------- 10. Decisiones contables ----------
s = pres.addSlide(); s.background = { color: C.light };
title(s, 'Decisiones que protegen las cifras');
const dec = [
  ['Venta de contado atribuida a quien emitió', 'Factura.UsuarioEmisorId (V32)', 'TC207'],
  ['El cuadre conserva cobros de clientes desactivados', 'IgnoreQueryFilters en CuadreCajaService', 'TC205'],
  ['Cuenta en litigio no es "vencida"', 'PoliticaCobranza.EstaVencida', 'TC206'],
  ['Puertos y sondeo del broker en 127.0.0.1', 'docker-compose.yml, RabbitMqRealTests', '8 casos reales'],
  ['Contado pagado sin CxC cuadra en cero', 'facturas/cobro.ts de la SPA', 'cobro.test.ts'],
].map((r) => [cell(r[0], { bold: true }), cell(r[1]), cell(r[2])]);
s.addTable([[hdr('Decisión'), hdr('Dónde'), hdr('Prueba')], ...dec], {
  x: 0.5, y: 1.2, w: 9, colW: [3.9, 3.4, 1.7], rowH: 0.55, fontFace: F, color: C.ink,
  border: { type: 'solid', color: C.line, pt: 0.75 }, valign: 'middle',
});
who(s, 'Presenta: Jose Vasquez (Base de datos)');
s.addNotes('Presenta: Jose. Cada decisión salió de una revisión adversarial y tiene su prueba. Docker publica en loopback IPv4; sondear localhost en Windows podía elegir IPv6 y omitir pruebas aunque RabbitMQ estuviera arriba.');

// ---------- 11. Calidad ----------
s = pres.addSlide(); s.background = { color: C.navy };
title(s, 'Calidad verificada', true);
const stats = [['829', 'pruebas por versión\nde .NET (8 y 10)'], ['158', 'casos de la matriz\n(TC70 a TC227)'], ['87 + 2', 'pruebas de la SPA\n(Vitest + Playwright)'], ['40', 'aserciones Newman\nen 31 solicitudes']];
stats.forEach((t, i) => {
  const x = 0.5 + i * 2.28;
  s.addShape(pres.shapes.ROUNDED_RECTANGLE, { x, y: 1.35, w: 2.1, h: 2.4, fill: { color: '2E3D63' }, line: { color: '2E3D63' }, rectRadius: 0.1 });
  s.addText(t[0], { x, y: 1.6, w: 2.1, h: 0.95, fontFace: FH, fontSize: 36, bold: true, color: '7FE0B0', align: 'center', valign: 'middle', margin: 0, isTextBox: true });
  s.addText(t[1], { x: x + 0.1, y: 2.65, w: 1.9, h: 0.9, fontFace: F, fontSize: 12, color: C.white, align: 'center', valign: 'top', margin: 0, isTextBox: true });
});
s.addText('.NET y SPA verificados el 02/12 y Newman el 01/12, con RabbitMQ real (equivalente a scripts/probar-todo.ps1 -ConRabbitMq).', { x: 0.5, y: 4.05, w: 9, h: 0.8, fontFace: F, fontSize: 13, color: 'CADCFC', margin: 0, valign: 'top', isTextBox: true });
who(s, 'Presenta: Kevin De Los Santos (Testing)', true);
s.addNotes('Presenta: Kevin. Matriz completa en docs/11_MATRIZ_PRUEBAS_PARTE3.md. Las pruebas con RabbitMQ real se corren con Web y Worker detenidos porque recrean las colas. Corrida del 02/12/2026.');

// ---------- 12. Demo ----------
s = pres.addSlide(); s.background = { color: C.white };
title(s, 'Demostración en vivo');
[
  ['Swagger', 'Rutas, esquema Bearer y contratos en /swagger'],
  ['Newman', 'scripts/demo-flujo-integral.ps1: 27 solicitudes, 34 aserciones'],
  ['SPA', 'Login, catálogo, búsqueda y carrito'],
  ['Venta', 'Nueva venta por la API; reintento sin duplicar'],
  ['Factura', 'Detalle, estado DGII simulado y descarga del PDF'],
  ['RabbitMQ', 'docker compose ps y panel: eventos publicados y procesados'],
  ['Recibo', 'Un cobro genera PagoRegistrado y su recibo .eml'],
].forEach((t, i) => {
  const y = 1.15 + i * 0.55;
  badge(s, i + 1, 0.5, y, 0.4);
  s.addText([{ text: t[0] + '  ', options: { bold: true, color: C.navy } }, { text: t[1], options: { color: C.grey } }], { x: 1.1, y, w: 8.3, h: 0.4, fontFace: F, fontSize: 14, valign: 'middle', margin: 0, isTextBox: true });
});
who(s, 'Conduce: Kevin De Los Santos · guion en docs/entregables/Guion_Demostracion_Parte3.md');
s.addNotes('Antes de empezar: docker compose up -d hasta ver novatech-rabbitmq healthy; Web, Worker y SPA arriba. No reinicializar NovaTechDb. La clave de administrador está en user-secrets: no mostrarla en pantalla. Newman crea una venta y factura nuevas cada vez que se ejecuta.');

// ---------- 13. Cierre ----------
s = pres.addSlide(); s.background = { color: C.navy };
title(s, 'Límites y siguientes pasos', true);
const next = [
  'Emisión fiscal simulada: integrar y homologar con la DGII real',
  'Recibos .eml: conectar un proveedor de correo (SMTP o API)',
  'Llevar prefacturas, devoluciones y anulación a la SPA',
  'Edición auditada de los parámetros fiscales',
];
s.addText(next.map((t, i) => ({ text: t, options: { bullet: true, breakLine: i < next.length - 1 } })), { x: 0.5, y: 1.3, w: 9, h: 2.4, fontFace: F, fontSize: 16, color: C.white, valign: 'top', paraSpaceAfter: 10, margin: 0, isTextBox: true });
s.addText('Gracias. ¿Preguntas?', { x: 0.5, y: 3.9, w: 9, h: 0.8, fontFace: FH, fontSize: 32, bold: true, color: '7FE0B0', margin: 0, isTextBox: true });
who(s, 'Cierra: Yessel Encarnacion (líder)', true);
s.addNotes('Presenta: Yessel. Redirigir preguntas: API, JWT y Worker a Saul; outbox, migraciones y cifras a Jose; SPA a Emmanuel; facturación y documentación a Railinzon; pruebas y demo a Kevin.');

pres.writeFile({ fileName: OUT }).then((f) => console.log('OK', f));
