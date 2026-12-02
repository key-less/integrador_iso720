// Informe técnico de la Parte 3 (API REST, mensajería, Worker y SPA). Mismo estilo que build_doc_parte2.js;
// convierte docs/10 y docs/11 y agrega las capturas 100-108 y 111-114 de docs/evidencias.
const fs = require('fs');
const path = require('path');
const {
  Document, Packer, Paragraph, TextRun, HeadingLevel, AlignmentType, Table, TableRow, TableCell,
  WidthType, ShadingType, BorderStyle, ImageRun, PageBreak, TableOfContents, Footer, Header,
  PageNumber, LevelFormat, TabStopType,
} = require('docx');

const ROOT = require('path').resolve(__dirname, '../../..').split(String.fromCharCode(92)).join('/');
const DOCS = ROOT + '/docs';
const EVID = DOCS + '/evidencias';
const DIAG = require('path').resolve(__dirname, 'diagramas').split(String.fromCharCode(92)).join('/');
const OUT = DOCS + '/entregables/Informe_Tecnico_Parte3_NovaTech_ISO720.docx';

const FONT = 'Arial';
const MONO = 'Consolas';
const CONTENT_W = 9360; // 6.5in en DXA
const COLORS = { navy: '1F2A44', gray: '6B7280', head: 'E8ECF4', code: 'F3F4F6', line: 'BFC5D2' };

// ---------- utilidades ----------
function clean(s) {
  return s
    .replace(/[\u{1F000}-\u{1FFFF}\u2600-\u27BF\u2B00-\u2BFF\uFE0F]/gu, '')
    .replace(/\\\(\s*\\ge\s*(\d*)\s*\\\)/g, '≥ $1')
    .replace(/\\\(\s*\\le\s*(\d*)\s*\\\)/g, '≤ $1')
    .replace(/\\\((.*?)\\\)/g, '$1')
    .replace(/\\ge/g, '≥')
    .replace(/\s{2,}/g, ' ')
    .trim();
}

function pngSize(file) {
  const b = fs.readFileSync(file);
  return { w: b.readUInt32BE(16), h: b.readUInt32BE(20) };
}

// ---------- inline ----------
function inline(text, base = {}) {
  text = clean(text);
  const runs = [];
  const re = /(`[^`]+`|\*\*[^*]+\*\*|\*[^*\s][^*]*\*|\[[^\]]+\]\([^)]+\))/g;
  let last = 0, m;
  const push = (t, o = {}) => { if (t) runs.push(new TextRun({ text: t, font: FONT, ...base, ...o })); };
  while ((m = re.exec(text))) {
    push(text.slice(last, m.index));
    const tok = m[0];
    if (tok.startsWith('`')) push(tok.slice(1, -1), { font: MONO, size: (base.size || 22) - 2, shading: { type: ShadingType.CLEAR, fill: COLORS.code } });
    else if (tok.startsWith('**')) inline(tok.slice(2, -2), { ...base, bold: true }).forEach((r) => runs.push(r));
    else if (tok.startsWith('*')) inline(tok.slice(1, -1), { ...base, italics: true }).forEach((r) => runs.push(r));
    else inline(tok.slice(1, tok.indexOf(']')), base).forEach((r) => runs.push(r));
    last = m.index + tok.length;
  }
  push(text.slice(last));
  return runs;
}

// ---------- bloques ----------
let orderedInstance = 0;

function table(rows) {
  const cells = rows.filter((r) => !/^\s*\|?\s*:?-{2,}/.test(r)).map((r) => {
    let t = r.trim();
    if (t.startsWith('|')) t = t.slice(1);
    if (t.endsWith('|')) t = t.slice(0, -1);
    return t.split(/(?<!\\)\|/).map((c) => c.replace(/\\\|/g, '|').trim());
  });
  const n = Math.max(...cells.map((r) => r.length));
  const weights = [];
  for (let c = 0; c < n; c++) {
    const lens = cells.map((r) => (r[c] || '').replace(/[*`]/g, '').length);
    weights.push(Math.min(Math.max(...lens, 6), 45));
  }
  const sum = weights.reduce((a, b) => a + b, 0);
  const minW = [];
  for (let c = 0; c < n; c++) {
    const words = cells.flatMap((r) => (r[c] || '').replace(/[*`]/g, '').split(/\s+/)).map((w) => w.length);
    minW.push(Math.min(Math.max(...words, 4) * 105 + 220, 2400));
  }
  let widths = weights.map((w, c) => Math.max(Math.round((w / sum) * CONTENT_W), minW[c]));
  const over = widths.reduce((a, b) => a + b, 0) - CONTENT_W;
  widths[widths.indexOf(Math.max(...widths))] -= over;
  const border = { style: BorderStyle.SINGLE, size: 4, color: COLORS.line };
  const borders = { top: border, bottom: border, left: border, right: border };
  return new Table({
    width: { size: CONTENT_W, type: WidthType.DXA },
    columnWidths: widths,
    rows: cells.map((r, ri) => new TableRow({
      tableHeader: ri === 0,
      cantSplit: true,
      children: widths.map((w, ci) => new TableCell({
        width: { size: w, type: WidthType.DXA },
        borders,
        shading: ri === 0 ? { type: ShadingType.CLEAR, fill: COLORS.head } : undefined,
        margins: { top: 50, bottom: 50, left: 90, right: 90 },
        children: (r[ci] || '').split(/<br\s*\/?>/i).map((part) => new Paragraph({
          spacing: { after: 0 },
          children: inline(part, { size: 18, bold: ri === 0 }),
        })),
      })),
    })),
  });
}

function codeBlock(lines) {
  return lines.map((l, i) => new Paragraph({
    spacing: { after: 0, line: 240 },
    shading: { type: ShadingType.CLEAR, fill: COLORS.code },
    border: { left: { style: BorderStyle.SINGLE, size: 12, color: COLORS.navy, space: 6 } },
    indent: { left: 120 },
    keepLines: true,
    children: [new TextRun({ text: l.replace(/\t/g, '    ') || ' ', font: MONO, size: 17 })],
  }));
}

function image(file, maxW = 600, maxH = 690) {
  const { w, h } = pngSize(file);
  const k = Math.min(maxW / w, maxH / h, 1);
  return new Paragraph({
    alignment: AlignmentType.CENTER,
    spacing: { before: 120, after: 60 },
    keepNext: true,
    children: [new ImageRun({ type: 'png', data: fs.readFileSync(file), transformation: { width: Math.round(w * k), height: Math.round(h * k) } })],
  });
}

function caption(text) {
  return new Paragraph({
    alignment: AlignmentType.CENTER,
    spacing: { after: 240 },
    children: [new TextRun({ text, font: FONT, size: 18, italics: true, color: COLORS.gray })],
  });
}

function h(level, text, pageBreak = false) {
  return new Paragraph({
    heading: level,
    pageBreakBefore: pageBreak,
    children: [new TextRun({ text: clean(text).replace(/`/g, ''), font: FONT })],
  });
}

function body(text, opts = {}) {
  return new Paragraph({ spacing: { after: 120, line: 276 }, ...opts, children: inline(text, { size: 22 }) });
}

// ---------- markdown → bloques ----------
const diagrams = [DIAG + '/diag_arquitectura.png', DIAG + '/diag_mer.png'];
let diagIdx = 0;

function markdown(src, { skipFirstH1 = false } = {}) {
  const lines = src.replace(/\r/g, '').split('\n');
  const out = [];
  let i = 0, para = [], seenH1 = false;
  const flush = () => { if (para.length) { out.push(body(para.join(' '))); para = []; } };
  while (i < lines.length) {
    const line = lines[i];
    if (/^\s*```/.test(line)) {
      const ind = line.match(/^\s*/)[0].length;
      flush();
      const lang = line.replace(/^\s*```/, '').trim();
      const buf = [];
      i++;
      while (i < lines.length && !/^\s*```/.test(lines[i])) buf.push(lines[i++].slice(Math.min(ind, lines[i].length - lines[i].trimStart().length)));
      i++;
      if (lang === 'mermaid') {
        const f = diagrams[diagIdx++];
        out.push(image(f, 610, 720), caption(diagIdx === 1 ? 'Figura: arquitectura por capas de NovaTech' : 'Figura: modelo entidad-relación de NovaTech'));
      } else out.push(...codeBlock(buf), new Paragraph({ spacing: { after: 120 }, children: [] }));
      continue;
    }
    if (/^\|/.test(line)) {
      flush();
      const buf = [];
      while (i < lines.length && /^\|/.test(lines[i])) buf.push(lines[i++]);
      out.push(table(buf), new Paragraph({ spacing: { after: 120 }, children: [] }));
      continue;
    }
    const hm = line.match(/^(#{1,6})\s+(.*)$/);
    if (hm) {
      flush();
      const lvl = hm[1].length;
      if (lvl === 1) {
        if (!seenH1 && skipFirstH1) { seenH1 = true; i++; continue; }
        seenH1 = true;
        out.push(h(HeadingLevel.HEADING_1, hm[2], true));
      } else if (lvl === 2 && /^Proyecto Integrador/.test(hm[2])) {
        // subtítulo repetido en cada archivo
      } else out.push(h([null, null, HeadingLevel.HEADING_2, HeadingLevel.HEADING_3, HeadingLevel.HEADING_4, HeadingLevel.HEADING_4, HeadingLevel.HEADING_4][lvl], hm[2]));
      i++;
      continue;
    }
    if (/^\s*([-*_])\1{2,}\s*$/.test(line)) { flush(); i++; continue; }
    if (/^>\s?/.test(line)) {
      flush();
      const buf = [];
      while (i < lines.length && /^>\s?/.test(lines[i])) buf.push(lines[i++].replace(/^>\s?/, ''));
      out.push(new Paragraph({
        spacing: { after: 120 },
        indent: { left: 360 },
        border: { left: { style: BorderStyle.SINGLE, size: 18, color: COLORS.line, space: 8 } },
        children: inline(buf.join(' '), { size: 21, italics: true, color: '444444' }),
      }));
      continue;
    }
    const lm = line.match(/^(\s*)([-*]|\d+\.)\s+(.*)$/);
    if (lm) {
      flush();
      const ordered = /\d/.test(lm[2]);
      const lvl = Math.min(Math.floor(lm[1].length / 2), 2);
      if (ordered && lvl === 0 && !(lines[i - 1] && /^\s*\d+\./.test(lines[i - 1]))) orderedInstance++;
      let txt = lm[3];
      const cb = txt.match(/^\[([ xX])\]\s+(.*)$/);
      if (cb) {
        out.push(new Paragraph({
          spacing: { after: 80, line: 276 },
          indent: { left: 360 + lvl * 360, hanging: 300 },
          children: [new TextRun({ text: (cb[1] === ' ' ? '☐' : '☑') + '  ', font: 'Segoe UI Symbol', size: 22 }), ...inline(cb[2], { size: 22 })],
        }));
      } else {
        out.push(new Paragraph({
          spacing: { after: 80, line: 276 },
          numbering: ordered
            ? { reference: 'num', level: lvl, instance: orderedInstance }
            : { reference: 'bul', level: lvl },
          children: inline(txt, { size: 22 }),
        }));
      }
      i++;
      continue;
    }
    if (/^\s*$/.test(line)) { flush(); i++; continue; }
    // continuación de ítem de lista (línea con sangría)
    if (/^\s{2,}\S/.test(line) && out.length && lines[i - 1] && /^\s*([-*]|\d+\.)\s/.test(lines[i - 1])) {
      out.push(new Paragraph({ spacing: { after: 80 }, indent: { left: 720 }, children: inline(line.trim(), { size: 22 }) }));
      i++;
      continue;
    }
    para.push(line.trim());
    i++;
  }
  flush();
  return out;
}

// ---------- portada ----------
function cover() {
  const c = (text, o = {}) => new Paragraph({
    alignment: AlignmentType.CENTER,
    spacing: { before: o.before || 0, after: o.after || 0, line: 300 },
    children: [new TextRun({ text, font: FONT, size: o.size || 24, bold: !!o.bold })],
  });
  const label = (t) => c(t, { bold: true, before: 360 });
  const students = [
    ['Yessel Encarnacion', 'A00117375'],
    ['Emmanuel Tejeda', 'A00117713'],
    ['Saul Enrique', 'A00117028'],
    ['Jose Vasquez', 'A00115558'],
    ['Kevin Alejandro De Los Santos Rosario', 'A00116290'],
    ['Railinzon Amansio', 'A00113580'],
  ];
  return [
    image(path.resolve(__dirname, 'assets/logo_unapec.png'), 360, 120),
    label('Tema:'),
    c('Proyecto Integrador, Parte 3: Servicios Web, Mensajería Empresarial e Integración de NovaTech Solutions (Informe Técnico)', { bold: true }),
    label('Asignatura:'),
    c('Desarrollo de Software con Tecnología Open Source II (ISO-720)'),
    label('Estudiantes:'),
    ...students.map(([n, m]) => c(`${n}  (${m})`)),
    label('Profesor:'),
    c('Arnaldo Abreu'),
    c('Santo Domingo, D.N.', { before: 900 }),
    c('República Dominicana'),
    c('Noviembre 2026'),
  ];
}

// ---------- equipo y roles ----------
const EQUIPO = [
  ['Yessel Encarnacion', 'A00117375', 'Líder o coordinador del proyecto', 'Gobernanza, arquitectura de la solución, cumplimiento de la rúbrica y coordinación del equipo.'],
  ['Emmanuel Tejeda', 'A00117713', 'Responsable Front-End', 'Vistas Razor, layout corporativo, menú, búsquedas, alertas y validación en cliente.'],
  ['Saul Enrique', 'A00117028', 'Responsable Back-End', 'Controladores MVC, servicios, reglas de negocio, DTOs e inyección de dependencias.'],
  ['Jose Vasquez', 'A00115558', 'Responsable de base de datos', 'Modelo MER, entidades, Fluent API, DbContext, migraciones, índices y datos semilla.'],
  ['Kevin Alejandro De Los Santos Rosario', 'A00116290', 'Responsable de testing y documentación (testing)', 'Matriz de pruebas, suite xUnit, ejecución de los casos TC y evidencias de ejecución.'],
  ['Railinzon Amansio', 'A00113580', 'Responsable de testing y documentación (documentación)', 'Documento técnico consolidado, presentación y guion de demostración.'],
];

function equipo() {
  const head = ['Integrante', 'Matrícula', 'Rol', 'Responsabilidad principal'];
  const rows = [head, ...EQUIPO].map((r) => '| ' + r.join(' | ') + ' |');
  rows.splice(1, 0, '|---|---|---|---|');
  return [
    h(HeadingLevel.HEADING_1, 'Equipo de trabajo y roles', true),
    body('El proyecto se desarrolla en equipo bajo los cinco roles definidos en `docs/roles`. Yessel Encarnacion es la líder del proyecto. El rol 5 (Testing y Documentación) se reparte entre dos integrantes, según las dos mitades de sus responsabilidades.'),
    table(rows),
    new Paragraph({ spacing: { after: 120 }, children: [] }),
  ];
}

// ---------- anexo de evidencias ----------
// Evidencias de la Parte 3: corrida real del 26/11/2026 (Edge automatizado) y exploración Playwright del 27/11/2026.
const EVIDENCIAS_PARTE3 = [
  ['SPA de ventas (React)', [
    ['100_login_parte3', 'Inicio de sesión de la SPA: el JWT se guarda solo en memoria'],
    ['101_catalogo_parte3', 'Catálogo de productos consumido desde GET /api/productos'],
    ['102_catalogo_busqueda', 'Búsqueda en el catálogo'],
    ['103_catalogo_carrito', 'Carrito con total referencial; el servidor recalcula el oficial'],
    ['104_producto_detalle', 'Detalle de producto con existencia'],
    ['105_nueva_venta', 'Nueva venta enviada por POST /api/ventas con clave de operación idempotente'],
  ]],
  ['Facturas', [
    ['106_facturas', 'Consulta de facturas por identificador'],
    ['107_factura_detalle', 'Detalle de la factura: e-CF, estado DGII simulado, saldo y descarga del PDF'],
    ['108_factura_movil_playwright', 'Factura de la SPA a 390 px de ancho, sin desbordamiento horizontal (Playwright en Edge)'],
    ['111_spa_producto_creado', 'Alta de producto en la SPA: POST /api/productos respondió 201 y el formulario queda listo para el siguiente'],
    ['112_spa_cliente_error_campo', 'Alta de cliente con un RNC de dígito verificador inválido: el 400 de la API se muestra junto al campo'],
    ['113_spa_cliente_creado', 'Cliente registrado desde la SPA, con su crédito disponible y el tipo de comprobante que recibirá'],
    ['114_spa_producto_movil', 'Formulario de alta de producto a 390 px de ancho, sin desbordamiento horizontal'],
  ]],
];

function anexoEvidencias() {
  const out = [h(HeadingLevel.HEADING_1, 'Anexo A. Evidencias de ejecución', true),
    body('Capturas de la corrida real del 26/11/2026 con Web, Worker, SPA y RabbitMQ en loopback (`https://localhost:7180` y `https://localhost:5173`), más la exploración con Playwright del 27/11/2026. La navegación se ejercitó con Edge automatizado; el registro detallado y sus comandos están en `docs/evidencias/LEEME_ejecucion.md` y `docs/evidencias/109_exploracion_playwright.md`. El resumen de Newman está en `docs/evidencias/100_newman_parte3.txt`. Las capturas 111 a 114 (alta de clientes y productos) son del 02/12/2026, con Chromium contra la API y SQL Server 2022 en Docker.')];
  for (const [grupo, items] of EVIDENCIAS_PARTE3) {
    out.push(h(HeadingLevel.HEADING_2, grupo));
    for (const [f, cap] of items) {
      out.push(image(`${EVID}/${f}.png`, 560, 560), caption(`${cap}  (${f}.png)`));
    }
  }
  return out;
}

function conclusiones() {
  const bullet = (t) => new Paragraph({ spacing: { after: 80, line: 276 }, numbering: { reference: 'bul', level: 0 }, children: inline(t, { size: 22 }) });
  return [
    h(HeadingLevel.HEADING_1, 'Resultados y verificación', true),
    body('Pruebas automatizadas ejecutadas el 02/12/2026 (Newman, el 01/12), equivalentes a `scripts/probar-todo.ps1 -ConRabbitMq`, con RabbitMQ real en Docker.'),
    ...[
      '**Pruebas .NET:** 829 aprobadas, 0 omitidas y 0 fallidas en net8.0 y otras 829 en net10.0, con RabbitMQ real; ocho casos dependen del broker.',
      '**Matriz de la Parte 3:** 158 identificadores consecutivos, TC70–TC227, cada uno asociado al método de prueba del mismo ID (`docs/11_MATRIZ_PRUEBAS_PARTE3.md`).',
      '**SPA:** compilación y verificación de tipos correctas; Vitest 87/87 en 7 archivos (incluye el alta de clientes y productos); Playwright 2/2 (login y catálogo en escritorio y móvil). La corrida del 29/11 usó Edge y las del 01 y 02/12, Chromium.',
      '**Contrato HTTP:** Newman ejecutó 31 solicitudes y 40 aserciones, sin fallas (autenticación, catálogo, alta de clientes y productos, venta, reintento idempotente, factura, PDF, CORS y errores). Salida en `docs/evidencias/110_newman_alta_api.txt`.',
    ].map(bullet),
    body('La ejecución del 26/11/2026 quedó registrada en `docs/evidencias/LEEME_ejecucion.md`.'),
    ...[
      '**Base de datos:** se aplicaron las migraciones V30_Parte3, V31_PagoRegistrado y V32_EmisorFactura en `NovaTechDb`. La comprobación de EF no detectó cambios pendientes del modelo.',
    ].map(bullet),
    h(HeadingLevel.HEADING_2, 'Límites declarados'),
    ...[
      'La emisión fiscal es simulada (`EmisorEcfSimulado`); no hay homologación ni envío a la DGII real.',
      'El Worker deja los recibos como archivos `.eml`; no envía correo por SMTP.',
      'La SPA cubre el flujo de venta y factura; prefacturas, devoluciones, reportes y administración se operan desde la Web Razor.',
      'La navegación de las evidencias se hizo con Edge automatizado; no se registró una sesión exploratoria manual.',
    ].map(bullet),
  ];
}

// ---------- ensamblado ----------
const files = fs.readdirSync(DOCS).filter((f) => /^1[01]_.*\.md$/.test(f)).sort();
const children = [
  ...cover(),
  new Paragraph({ children: [new PageBreak()] }),
  new Paragraph({ heading: HeadingLevel.TITLE, alignment: AlignmentType.LEFT, children: [new TextRun({ text: 'Tabla de contenido', font: FONT })] }),
  new TableOfContents('Tabla de contenido', { hyperlink: true, headingStyleRange: '1-2' }),
];
children.push(...equipo());
for (const f of files) children.push(...markdown(fs.readFileSync(`${DOCS}/${f}`, 'utf8')));
children.push(...conclusiones());
children.push(...anexoEvidencias());

const numLevels = (fmt, texts) => [0, 1, 2].map((l) => ({
  level: l, format: fmt, text: texts[l], alignment: AlignmentType.LEFT,
  style: { paragraph: { indent: { left: 720 + l * 360, hanging: 360 } } },
}));
const instances = Array.from({ length: orderedInstance + 1 }, (_, i) => i);

const doc = new Document({
  creator: 'Equipo NovaTech',
  title: 'NovaTech Solutions, Informe Técnico (ISO-720, Parte 3)',
  features: { updateFields: true },
  styles: {
    default: { document: { run: { font: FONT, size: 22 } } },
    paragraphStyles: [
      { id: 'Title', name: 'Title', basedOn: 'Normal', run: { size: 36, bold: true, font: FONT, color: COLORS.navy }, paragraph: { spacing: { after: 240 } } },
      { id: 'Heading1', name: 'Heading 1', basedOn: 'Normal', next: 'Normal', quickFormat: true, run: { size: 32, bold: true, font: FONT, color: COLORS.navy }, paragraph: { spacing: { before: 240, after: 200 }, outlineLevel: 0, keepNext: true } },
      { id: 'Heading2', name: 'Heading 2', basedOn: 'Normal', next: 'Normal', quickFormat: true, run: { size: 26, bold: true, font: FONT, color: COLORS.navy }, paragraph: { spacing: { before: 280, after: 120 }, outlineLevel: 1, keepNext: true } },
      { id: 'Heading3', name: 'Heading 3', basedOn: 'Normal', next: 'Normal', quickFormat: true, run: { size: 23, bold: true, font: FONT, color: '2B3A5C' }, paragraph: { spacing: { before: 200, after: 100 }, outlineLevel: 2, keepNext: true } },
      { id: 'Heading4', name: 'Heading 4', basedOn: 'Normal', next: 'Normal', quickFormat: true, run: { size: 22, bold: true, italics: true, font: FONT }, paragraph: { spacing: { before: 160, after: 80 }, outlineLevel: 3, keepNext: true } },
    ],
  },
  numbering: {
    config: [
      { reference: 'bul', levels: numLevels(LevelFormat.BULLET, ['•', '–', '·']) },
      { reference: 'num', levels: numLevels(LevelFormat.DECIMAL, ['%1.', '%2.', '%3.']) },
    ],
  },
  sections: [{
    properties: {
      titlePage: true,
      page: { size: { width: 12240, height: 15840 }, margin: { top: 1440, right: 1440, bottom: 1440, left: 1440 } },
    },
    headers: {
      default: new Header({ children: [new Paragraph({ alignment: AlignmentType.RIGHT, border: { bottom: { style: BorderStyle.SINGLE, size: 4, color: COLORS.line, space: 4 } }, children: [new TextRun({ text: 'NovaTech Solutions · ISO-720 Proyecto Integrador, Parte 3', font: FONT, size: 16, color: COLORS.gray })] })] }),
      first: new Header({ children: [new Paragraph({ children: [] })] }),
    },
    footers: {
      default: new Footer({ children: [new Paragraph({ alignment: AlignmentType.CENTER, children: [new TextRun({ text: 'Página ', font: FONT, size: 18, color: COLORS.gray }), new TextRun({ children: [PageNumber.CURRENT], font: FONT, size: 18, color: COLORS.gray })] })] }),
      first: new Footer({ children: [new Paragraph({ children: [] })] }),
    },
    children,
  }],
});

fs.mkdirSync(path.dirname(OUT), { recursive: true });
Packer.toBuffer(doc).then((buf) => { fs.writeFileSync(OUT, buf); console.log('OK', OUT, (buf.length / 1024 / 1024).toFixed(1) + ' MB'); });
