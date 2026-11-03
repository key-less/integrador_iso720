const pptxgen = require('pptxgenjs');
const fs = require('fs');

const EVID = require('path').resolve(__dirname, '../../evidencias').split(String.fromCharCode(92)).join('/') + '/';
const DIAG = require('path').resolve(__dirname, 'diagramas').split(String.fromCharCode(92)).join('/') + '/';
const OUT = require('path').resolve(__dirname, '../Presentacion_NovaTech_ISO720.pptx');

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
pres.title = 'NovaTech Solutions, Proyecto Integrador ISO-720 (Parte 1)';
pres.author = 'Equipo NovaTech';

function title(slide, text, dark = false) {
  slide.addText(text, { x: 0.5, y: 0.3, w: 9, h: 0.7, fontFace: FH, fontSize: 30, bold: true, color: dark ? C.white : C.navy, margin: 0, isTextBox: true });
}
function badge(slide, n, x, y, d = 0.42, fill = C.green) {
  slide.addShape(pres.shapes.OVAL, { x, y, w: d, h: d, fill: { color: fill }, line: { color: fill } });
  slide.addText(String(n), { x, y, w: d, h: d, align: 'center', valign: 'middle', fontFace: F, fontSize: 14, bold: true, color: C.white, margin: 0, isTextBox: true });
}
function who(slide, text, dark = false) {
  slide.addText(text, { x: 0.5, y: 5.2, w: 9, h: 0.25, fontFace: F, fontSize: 10, color: dark ? 'AEB8CC' : C.grey, margin: 0, isTextBox: true });
}

// ---------- 1. Portada ----------
let s = pres.addSlide(); s.background = { color: C.navy };
s.addText('NovaTech Solutions', { x: 0.6, y: 0.9, w: 5.2, h: 0.9, fontFace: FH, fontSize: 40, bold: true, color: C.white, margin: 0, isTextBox: true });
s.addText('Sistema de Gestión Empresarial\nProyecto Integrador, Parte 1', { x: 0.6, y: 1.85, w: 5.2, h: 0.9, fontFace: F, fontSize: 18, color: 'CADCFC', margin: 0, isTextBox: true });
s.addText([
  { text: 'Desarrollo de Software con Tecnología Open Source II (ISO-720)', options: { breakLine: true } },
  { text: 'Universidad APEC (UNAPEC)', options: { breakLine: true } },
  { text: 'Profesor: Arnaldo Abreu' },
], { x: 0.6, y: 3.0, w: 5.2, h: 0.9, fontFace: F, fontSize: 13, color: C.white, margin: 0, paraSpaceAfter: 4, isTextBox: true });
s.addText('Yessel Encarnacion · Emmanuel Tejeda · Saul Enrique\nJose Vasquez · Kevin De Los Santos · Railinzon Amansio', { x: 0.6, y: 4.3, w: 5.4, h: 0.7, fontFace: F, fontSize: 12, color: 'AEB8CC', margin: 0, isTextBox: true });
fit(s, EVID + '02_dashboard.png', 6.1, 1.3, 3.5, 2.9);
s.addNotes('Presenta: Yessel Encarnacion (líder). Saludo y contexto: proyecto integrador de ISO-720, sistema NovaTech Enterprise Core System. Anunciar el orden de la presentación y quién habla en cada parte (ver diapositiva de equipo y roles).');

// ---------- 2. Problema ----------
s = pres.addSlide(); s.background = { color: C.light };
title(s, 'El problema: datos dispersos y sin control');
const prob = [
  ['Información dispersa', 'Clientes, catálogo e inventario viven en hojas de Excel enviadas por correo: datos duplicados y versiones desactualizadas.'],
  ['Stock sin validar', 'Se vende sin ver el inventario real: quiebres de stock y despachos tardíos.'],
  ['Sin flujo transaccional', 'Facturación y cuentas por cobrar semi-manuales: sin control de límites de crédito ni saldos vencidos.'],
  ['Sin control de acceso', 'Cualquiera cambia precios o estados sin dejar rastro (sin roles ni auditoría).'],
];
prob.forEach((p, i) => {
  const x = 0.5 + (i % 2) * 4.55, y = 1.25 + Math.floor(i / 2) * 1.7;
  s.addShape(pres.shapes.ROUNDED_RECTANGLE, { x, y, w: 4.35, h: 1.5, fill: { color: C.white }, line: { color: C.line, width: 0.75 }, rectRadius: 0.08, shadow: mkShadow() });
  badge(s, i + 1, x + 0.2, y + 0.2);
  s.addText(p[0], { x: x + 0.78, y: y + 0.17, w: 3.4, h: 0.45, fontFace: F, fontSize: 16, bold: true, color: C.navy, margin: 0, isTextBox: true });
  s.addText(p[1], { x: x + 0.2, y: y + 0.72, w: 3.95, h: 0.7, fontFace: F, fontSize: 12, color: C.grey, margin: 0, valign: 'top', isTextBox: true });
});
s.addShape(pres.shapes.ROUNDED_RECTANGLE, { x: 0.5, y: 4.6, w: 9, h: 0.5, fill: { color: C.navy }, line: { color: C.navy }, rectRadius: 0.08 });
s.addText('Solución: NovaTech Enterprise Core System, una aplicación web ASP.NET Core 10 MVC con SQL Server', { x: 0.7, y: 4.6, w: 8.6, h: 0.5, fontFace: F, fontSize: 13, bold: true, color: C.white, valign: 'middle', margin: 0, isTextBox: true });
s.addNotes('Presenta: Yessel Encarnacion (líder). Explicar las cuatro deficiencias de NovaTech Solutions S.R.L. (docs/01 §2) y cómo la Parte 1 sienta la base: modelo de datos, CRUDs maestros, búsquedas y seguridad mínima. Las ventas, facturación y cuentas por cobrar quedan para la Parte 2.');

// ---------- 3. Arquitectura ----------
s = pres.addSlide(); s.background = { color: C.white };
title(s, 'Arquitectura MVC por capas');
const layers = [
  ['NovaTech.Web', 'Controladores, vistas Razor, autenticación'],
  ['NovaTech.Application', 'Servicios y reglas de negocio'],
  ['NovaTech.Infrastructure', 'DbContext, mapeo EF Core, migraciones'],
  ['NovaTech.Domain', 'Entidades y enumeraciones'],
];
layers.forEach((l, i) => {
  const y = 1.2 + i * 0.95;
  s.addShape(pres.shapes.ROUNDED_RECTANGLE, { x: 0.5, y, w: 4.6, h: 0.75, fill: { color: i === 0 ? C.navy : (i === 3 ? C.green : '2E3D63') }, line: { color: C.navy }, rectRadius: 0.08 });
  s.addText([{ text: l[0], options: { bold: true, fontSize: 14, breakLine: true } }, { text: l[1], options: { fontSize: 11 } }], { x: 0.7, y, w: 4.3, h: 0.75, fontFace: F, color: C.white, valign: 'middle', margin: 0, isTextBox: true });
  if (i < 3) s.addText('▼', { x: 2.6, y: y + 0.73, w: 0.4, h: 0.22, fontFace: F, fontSize: 10, color: C.grey, align: 'center', margin: 0, isTextBox: true });
});
s.addText([
  { text: 'Decisiones clave', options: { bold: true, fontSize: 16, color: C.navy, breakLine: true } },
  { text: 'Patrón MVC con separación en 4 proyectos', options: { bullet: true, breakLine: true } },
  { text: 'Inyección de dependencias en cada servicio (interfaces como IClienteService)', options: { bullet: true, breakLine: true } },
  { text: 'Application depende de Infrastructure a propósito: sin capa de repositorio, el DbContext hace de unidad de trabajo', options: { bullet: true, breakLine: true } },
  { text: 'Controladores delgados: validan el modelo y delegan al servicio', options: { bullet: true, breakLine: true } },
  { text: 'SOLID, DRY, KISS y YAGNI aplicados (docs/03 §4)', options: { bullet: true } },
], { x: 5.5, y: 1.2, w: 4.0, h: 3.7, fontFace: F, fontSize: 13, color: C.ink, valign: 'top', paraSpaceAfter: 8, margin: 0, isTextBox: true });
who(s, 'Presenta: Saul Enrique (Back-End)');
s.addNotes('Presenta: Saul Enrique (Back-End). Mostrar el flujo Usuario > Vista > Controlador > Servicio > DbContext > BD. Respuesta preparada si preguntan por qué Application referencia a Infrastructure: fue una decisión del equipo para evitar una capa de repositorio redundante sobre EF Core; si la Parte 2 exige independencia del proveedor, se introduce IApplicationDbContext en Application.');

// ---------- 4. Base de datos ----------
s = pres.addSlide(); s.background = { color: C.light };
title(s, 'Base de datos relacional en 3FN');
s.addText([
  { text: '10 tablas: Roles, Usuarios, Clientes, Categorías, Productos, Inventarios, Ventas, DetalleVentas, Facturas y CuentasPorCobrar', options: { bullet: true, breakLine: true } },
  { text: 'Code First con EF Core 10 y migración InitialCreate; script idempotente en docs/script.sql', options: { bullet: true, breakLine: true } },
  { text: 'Integridad: llaves foráneas con NO ACTION, índices únicos (documento, SKU, email) y restricciones CHECK', options: { bullet: true, breakLine: true } },
  { text: 'Borrado lógico con filtro global IsActive en 5 tablas maestras', options: { bullet: true, breakLine: true } },
  { text: 'Concurrencia optimista con RowVersion', options: { bullet: true, breakLine: true } },
  { text: 'Enumeraciones guardadas como texto', options: { bullet: true } },
], { x: 0.5, y: 1.2, w: 5.2, h: 3.8, fontFace: F, fontSize: 13, color: C.ink, valign: 'top', paraSpaceAfter: 8, margin: 0, isTextBox: true });
s.addShape(pres.shapes.ROUNDED_RECTANGLE, { x: 6.1, y: 0.95, w: 3.4, h: 4.3, fill: { color: C.white }, line: { color: C.line, width: 0.75 }, rectRadius: 0.06 });
fit(s, DIAG + 'diag_mer.png', 6.2, 1.0, 3.2, 4.2);
who(s, 'Presenta: Jose Vasquez (Base de Datos)');
s.addNotes('Presenta: Jose Vasquez (Base de Datos). Recorrer el MER: roles > usuarios > ventas > facturas > cuentas por cobrar, y categorías > productos > inventario (1 a 1). Puntos de defensa: por qué FK sin cascada (no se pierde historial), por qué soft delete con filtro global y IgnoreQueryFilters en las tablas financieras, qué hace RowVersion (evita sobrescribir ediciones concurrentes), cómo se aplican migraciones (dotnet ef database update).');

// ---------- 5. Módulos y búsquedas ----------
s = pres.addSlide(); s.background = { color: C.white };
title(s, 'CRUDs y búsqueda multi-criterio');
s.addText([
  { text: 'Cuatro módulos', options: { bold: true, color: C.navy, fontSize: 16, breakLine: true } },
  { text: 'Clientes, Productos, Categorías y Usuarios: crear, listar, editar, ver detalle y desactivar', options: { bullet: true, breakLine: true } },
  { text: 'Listados paginados con buscador y filtro de estado (activos, inactivos, todos)', options: { bullet: true, breakLine: true } },
  { text: 'Catálogo: SKU exacto, texto, categoría, rango de precio y existencias', options: { bullet: true, breakLine: true } },
  { text: 'Menú corporativo con módulos de la Parte 2 marcados "Próximamente"', options: { bullet: true } },
], { x: 0.5, y: 1.2, w: 3.9, h: 3.8, fontFace: F, fontSize: 13, color: C.ink, valign: 'top', paraSpaceAfter: 8, margin: 0, isTextBox: true });
fit(s, EVID + '35_productos_busqueda_multicriterio_TC08.png', 4.6, 1.1, 4.9, 3.9);
s.addText('TC-08: categoría Redes con precio entre 500 y 3000', { x: 4.6, y: 4.95, w: 4.9, h: 0.25, fontFace: F, fontSize: 10, italic: true, color: C.grey, align: 'center', margin: 0, isTextBox: true });
who(s, 'Presenta: Emmanuel Tejeda (Front-End)');
s.addNotes('Presenta: Emmanuel Tejeda (Front-End). Mostrar el layout con menú lateral, el buscador reutilizable (_BuscadorListado), el paginador, las alertas de éxito y error, y las validaciones jQuery Validate en cliente. Los textos de validación están en español (MensajesValidacionEspanol).');

// ---------- 6. Validaciones ----------
s = pres.addSlide(); s.background = { color: C.light };
title(s, 'Validación en dos capas: cliente y servidor');
fit(s, EVID + '13_clientes_duplicado_TC02.png', 0.5, 1.15, 4.4, 2.9);
fit(s, EVID + '14_clientes_limite_negativo_TC03.png', 5.1, 1.15, 4.4, 2.9);
s.addText('TC-02: documento duplicado bloqueado en servidor', { x: 0.5, y: 4.1, w: 4.4, h: 0.3, fontFace: F, fontSize: 11, italic: true, color: C.grey, align: 'center', margin: 0, isTextBox: true });
s.addText('TC-03: límite de crédito negativo rechazado', { x: 5.1, y: 4.1, w: 4.4, h: 0.3, fontFace: F, fontSize: 11, italic: true, color: C.grey, align: 'center', margin: 0, isTextBox: true });
const chips = ['TC-06  Precio menor al costo', 'TC-09  Categoría con productos activos', 'RNC y cédula con dígito verificador'];
chips.forEach((t, i) => {
  const x = 0.5 + i * 3.05;
  s.addShape(pres.shapes.ROUNDED_RECTANGLE, { x, y: 4.55, w: 2.9, h: 0.5, fill: { color: C.mint }, line: { color: C.green, width: 0.75 }, rectRadius: 0.25 });
  s.addText(t, { x, y: 4.55, w: 2.9, h: 0.5, fontFace: F, fontSize: 11, bold: true, color: '0F5132', align: 'center', valign: 'middle', margin: 0, isTextBox: true });
});
s.addNotes('Presenta: Saul Enrique (Back-End). Data Annotations validan en el navegador y de nuevo en el servidor (Model Binding). Las reglas de negocio viven en los servicios: documento único, límite >= 0, precio >= costo, categoría con productos no se desactiva, y producto con ventas pendientes no se desactiva. Los mensajes exactos están centralizados en MensajesNegocio.');

// ---------- 7. Seguridad ----------
s = pres.addSlide(); s.background = { color: C.white };
title(s, 'Seguridad desde la Parte 1');
const sec = [
  ['Autenticación por cookie', 'HttpOnly, Secure, SameSite=Strict y expiración deslizante de 30 minutos'],
  ['Autorización global', 'Toda la aplicación exige sesión; la política AdminOnly protege Usuarios'],
  ['Contraseñas con PBKDF2', 'HMAC-SHA256, 600,000 iteraciones y sal de 16 bytes; nunca texto plano'],
  ['Credenciales fuera del repo', 'El admin se siembra desde user-secrets o variables de entorno'],
];
sec.forEach((p, i) => {
  const y = 1.2 + i * 0.95;
  badge(s, i + 1, 0.5, y + 0.08);
  s.addText([{ text: p[0], options: { bold: true, fontSize: 15, color: C.navy, breakLine: true } }, { text: p[1], options: { fontSize: 11.5, color: C.grey } }], { x: 1.1, y, w: 4.1, h: 0.8, fontFace: F, valign: 'top', margin: 0, isTextBox: true });
});
fit(s, EVID + '04_rol_no_admin_acceso_denegado_usuarios.png', 5.5, 1.3, 4.0, 3.2);
s.addText('Un usuario con rol Almacén es rechazado en /Usuarios', { x: 5.5, y: 4.6, w: 4.0, h: 0.3, fontFace: F, fontSize: 10, italic: true, color: C.grey, align: 'center', margin: 0, isTextBox: true });
who(s, 'Presenta: Saul Enrique (Back-End)');
s.addNotes('Presenta: Saul Enrique (Back-End). Aclarar el alcance: la Parte 1 usa autenticación por cookie mínima; ASP.NET Core Identity (bloqueo de cuenta, restablecimiento de contraseña, 2FA) llega en la Parte 2. Detalle: el login muestra el mismo mensaje ante cualquier fallo y ejecuta un hash señuelo para no revelar qué correos existen; la sesión se revoca si el usuario se desactiva o cambia de rol.');

// ---------- 8. Calidad ----------
s = pres.addSlide(); s.background = { color: C.navy };
title(s, 'Calidad verificada', true);
const stats = [['331', 'pruebas automatizadas\npasando, 0 fallidas'], ['11 / 11', 'casos funcionales TC-01\na TC-11 aprobados'], ['0', 'errores y advertencias\nal compilar'], ['0', 'paquetes NuGet con\nvulnerabilidades']];
stats.forEach((t, i) => {
  const x = 0.5 + i * 2.28;
  s.addShape(pres.shapes.ROUNDED_RECTANGLE, { x, y: 1.35, w: 2.1, h: 2.4, fill: { color: '2E3D63' }, line: { color: '2E3D63' }, rectRadius: 0.1 });
  s.addText(t[0], { x, y: 1.6, w: 2.1, h: 0.95, fontFace: FH, fontSize: 40, bold: true, color: '7FE0B0', align: 'center', valign: 'middle', margin: 0, isTextBox: true });
  s.addText(t[1], { x: x + 0.1, y: 2.65, w: 1.9, h: 0.9, fontFace: F, fontSize: 12, color: C.white, align: 'center', valign: 'top', margin: 0, isTextBox: true });
});
s.addText('Pruebas unitarias sobre SQLite en memoria (índices, FK y CHECK activos), pruebas de integración HTTP con WebApplicationFactory y ejecución manual de la matriz contra LocalDB con verificación en la base de datos.', { x: 0.5, y: 4.05, w: 9, h: 0.8, fontFace: F, fontSize: 13, color: 'CADCFC', margin: 0, valign: 'top', isTextBox: true });
who(s, 'Presenta: Kevin De Los Santos (Testing)', true);
s.addNotes('Presenta: Kevin De Los Santos (Testing). Comandos para demostrar si el docente lo pide: dotnet build src/NovaTech.slnx --no-incremental y dotnet test src/NovaTech.slnx. Los nombres de las pruebas empiezan con el ID del caso (TC01_ a TC11_), lo que enlaza la matriz con el código.');

// ---------- 9. Matriz ----------
s = pres.addSlide(); s.background = { color: C.white };
title(s, 'Matriz de pruebas funcionales');
const hdr = (t) => ({ text: t, options: { bold: true, color: C.white, fill: { color: C.navy }, fontSize: 10.5 } });
const rows = [
  ['TC-01', 'Clientes', 'Registro con RNC válido'],
  ['TC-02', 'Clientes', 'Documento duplicado bloqueado'],
  ['TC-03', 'Clientes', 'Límite de crédito negativo rechazado'],
  ['TC-04', 'Clientes', 'Desactivación lógica (se conserva en BD)'],
  ['TC-05', 'Productos', 'SKU único y creación atómica de inventario'],
  ['TC-06', 'Productos', 'Precio inferior al costo rechazado'],
  ['TC-07', 'Productos', 'Búsqueda por SKU exacto'],
  ['TC-08', 'Productos', 'Búsqueda por categoría y rango de precio'],
  ['TC-09', 'Categorías', 'Desactivación protegida con productos'],
  ['TC-10', 'Usuarios', 'PasswordHash con PBKDF2, no texto plano'],
  ['TC-11', 'General', 'Página 404 corporativa'],
].map((r) => [
  { text: r[0], options: { bold: true, fontSize: 10.5 } }, { text: r[1], options: { fontSize: 10.5 } }, { text: r[2], options: { fontSize: 10.5 } },
  { text: 'Aprobado', options: { bold: true, color: C.green, fontSize: 10.5 } },
]);
s.addTable([[hdr('ID'), hdr('Módulo'), hdr('Caso de prueba'), hdr('Estado')], ...rows], {
  x: 0.5, y: 1.1, w: 9, colW: [0.9, 1.5, 5.2, 1.4], rowH: 0.33, fontFace: F, color: C.ink,
  border: { type: 'solid', color: C.line, pt: 0.75 }, valign: 'middle',
});
who(s, 'Presenta: Kevin De Los Santos (Testing). Evidencia completa en el Anexo A del documento técnico');
s.addNotes('Presenta: Kevin De Los Santos (Testing). Cada fila tiene captura de pantalla, verificación en la base de datos y prueba automatizada con el mismo ID. Si preguntan: la matriz se ejecutó el 01/10/2026 contra LocalDB.');

// ---------- 10. Equipo ----------
s = pres.addSlide(); s.background = { color: C.light };
title(s, 'Equipo y roles');
const team = [
  ['Yessel Encarnacion', 'Líder o coordinador del proyecto'],
  ['Emmanuel Tejeda', 'Responsable de Front-End'],
  ['Saul Enrique', 'Responsable de Back-End'],
  ['Jose Vasquez', 'Responsable de base de datos'],
  ['Kevin De Los Santos', 'Responsable de testing y documentación (testing)'],
  ['Railinzon Amansio', 'Responsable de testing y documentación (documentación)'],
];
team.forEach((t, i) => {
  const x = 0.5 + (i % 3) * 3.05, y = 1.3 + Math.floor(i / 3) * 1.9;
  s.addShape(pres.shapes.ROUNDED_RECTANGLE, { x, y, w: 2.9, h: 1.7, fill: { color: C.white }, line: { color: C.line, width: 0.75 }, rectRadius: 0.08, shadow: mkShadow() });
  s.addShape(pres.shapes.OVAL, { x: x + 0.2, y: y + 0.2, w: 0.55, h: 0.55, fill: { color: i === 0 ? C.green : C.navy }, line: { color: i === 0 ? C.green : C.navy } });
  s.addText(t[0].split(' ').map((w) => w[0]).slice(0, 2).join(''), { x: x + 0.2, y: y + 0.2, w: 0.55, h: 0.55, fontFace: F, fontSize: 14, bold: true, color: C.white, align: 'center', valign: 'middle', margin: 0, isTextBox: true });
  s.addText(t[0], { x: x + 0.2, y: y + 0.85, w: 2.55, h: 0.35, fontFace: F, fontSize: 14, bold: true, color: C.navy, margin: 0, isTextBox: true });
  s.addText(t[1], { x: x + 0.2, y: y + 1.2, w: 2.55, h: 0.4, fontFace: F, fontSize: 10.5, color: C.grey, margin: 0, valign: 'top', isTextBox: true });
});
who(s, 'Presenta: Railinzon Amansio (Documentación)');
s.addNotes('Presenta: Railinzon Amansio (Documentación). Los cinco roles están definidos en docs/roles; el rol de testing y documentación se reparte entre dos integrantes. Mencionar los entregables: documento técnico consolidado, evidencias de ejecución, esta presentación y el guion de demostración.');

// ---------- 11. Demo ----------
s = pres.addSlide(); s.background = { color: C.white };
title(s, 'Demostración en vivo (ruta dorada)');
const steps = [
  ['Login', 'Entrar como administrador y mostrar el menú'],
  ['Cliente', 'Crear RNC 131000002; repetirlo para ver TC-02'],
  ['Crédito', 'Probar límite -5000 (TC-03)'],
  ['Producto', 'Crear SKU con precio menor al costo (TC-06)'],
  ['Búsqueda', 'SKU-SRV-01 y Redes 500 a 3000 (TC-07, TC-08)'],
  ['Categoría', 'Intentar desactivar Redes (TC-09)'],
  ['Seguridad', 'Usuario Almacén en /Usuarios y URL inexistente (TC-11)'],
];
steps.forEach((t, i) => {
  const y = 1.15 + i * 0.55;
  badge(s, i + 1, 0.5, y, 0.4);
  s.addText([{ text: t[0] + '  ', options: { bold: true, color: C.navy } }, { text: t[1], options: { color: C.grey } }], { x: 1.1, y, w: 8.3, h: 0.4, fontFace: F, fontSize: 14, valign: 'middle', margin: 0, isTextBox: true });
});
who(s, 'Conduce: Kevin De Los Santos · apoyo del equipo en cada módulo');
s.addNotes('Seguir el guion de demostración (docs/entregables/Guion_Demostracion_NovaTech.md): quién habla, qué se proyecta, qué datos se ingresan y qué respuesta se resalta. Antes de empezar: base de datos recién creada y aplicación corriendo en https://localhost:7180.');

// ---------- 12. Cierre ----------
s = pres.addSlide(); s.background = { color: C.navy };
title(s, 'Siguiente: Parte 2', true);
const next = ['ASP.NET Core Identity: bloqueo de cuenta, restablecimiento de contraseña y 2FA', 'Auditoría real: CreatedBy y ModifiedBy desde el usuario autenticado', 'Ventas con descuento atómico de inventario, facturación y cuentas por cobrar', 'Reportes y los módulos marcados "Próximamente"'];
s.addText(next.map((t, i) => ({ text: t, options: { bullet: true, breakLine: i < next.length - 1 } })), { x: 0.5, y: 1.3, w: 9, h: 2.4, fontFace: F, fontSize: 16, color: C.white, valign: 'top', paraSpaceAfter: 10, margin: 0, isTextBox: true });
s.addText('Gracias. ¿Preguntas?', { x: 0.5, y: 3.9, w: 9, h: 0.8, fontFace: FH, fontSize: 32, bold: true, color: '7FE0B0', margin: 0, isTextBox: true });
who(s, 'Cierra: Yessel Encarnacion (líder)', true);
s.addNotes('Presenta: Yessel Encarnacion (líder). Cerrar con el alcance de la Parte 2 y abrir preguntas. Redirigir cada pregunta técnica al responsable del rol: arquitectura y servicios a Saul, base de datos a Jose, interfaz a Emmanuel, pruebas a Kevin, documentación a Railinzon.');

pres.writeFile({ fileName: OUT }).then((f) => console.log('OK', f));
