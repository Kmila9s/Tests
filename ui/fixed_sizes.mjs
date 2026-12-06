#!/usr/bin/env node
// Candado de la regla 29 (sin tamaños fijos en la UI): cuenta los valores en px
// de la UI de Kmila.Shared y falla si un archivo tiene más que su línea base.
//
//   node Tests/ui/fixed_sizes.mjs                  comprueba contra fixed_sizes_baseline.json
//   node Tests/ui/fixed_sizes.mjs --update         reescribe la línea base (solo si nada subió)
//   node Tests/ui/fixed_sizes.mjs --update --allow-increase   la reescribe aunque algo suba (queda constancia)
//   node Tests/ui/fixed_sizes.mjs --list Components/Foo.razor  lista cada px de un archivo
//   node Tests/ui/fixed_sizes.mjs --root <dir>     raíz que contiene App/Kmila/Kmila.Shared
//
// Qué se cuenta (rutas relativas a App/Kmila/Kmila.Shared):
//   - wwwroot/css/*.css, wwwroot/app.css y todo *.razor.css;
//   - los atributos style="…" de los .razor, incluidos los interpolados (@(expr)px);
//   - las cadenas de C# de los bloques @code/@functions/@{ } y expresiones @(…) de los
//     .razor y de todo .cs: "12px", $"{x}px" y una cadena que empieza con px
//     (.Append(x).Append("px;")), que es la misma unidad pegada a un número calculado.
// Un px es un número seguido de px. No cuentan 0px, 1px ni -1px (líneas de 1px), ni lo que
// está en comentarios (/* */, @* *@, //) ni dentro de url(…). Los px de @media/@container
// sí cuentan: la regla pide em ahí.
// Exclusiones: bin/, obj/, wwwroot/{lib,bootstrap,Learn,Concepts,anatomia,api-docs,Practice,Templates}/.
// Sin dependencias: solo Node.

import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { execFileSync } from 'node:child_process';

const SCRIPT_DIR = path.dirname(fileURLToPath(import.meta.url));
const BASELINE_PATH = path.join(SCRIPT_DIR, 'fixed_sizes_baseline.json');
const SHARED_REL = 'App/Kmila/Kmila.Shared';
const EXCLUDED_PREFIXES = ['lib', 'bootstrap', 'Learn', 'Concepts', 'anatomia', 'api-docs', 'Practice', 'Templates']
  .map(d => `wwwroot/${d}/`);
const RULE_HINT = 'cambia esos valores a rem, %, fr, clamp() o cqi (regla 29; excepciones: 0, 1px y var(--tap)); en @media/@container usa em.';

// ─── Detección de px ─────────────────────────────────────────────────────────

const PX = /(?<![\w.#-])-?\d*\.?\d+px\b/g;
const ID_START = /[A-Za-z_]/;
const ID_CHAR = /[A-Za-z0-9_]/;
const CHAR_LITERAL = /'(?:\\(?:u[0-9A-Fa-f]{4}|U[0-9A-Fa-f]{8}|x[0-9A-Fa-f]{1,4}|[^\n])|[^'\\\n])'/y;

/** 0px, 1px y -1px (y sus equivalentes numéricos) no son tamaños fijos: son líneas de 1px o nada. */
function allowed(value) {
  const n = Number.parseFloat(value);
  return n === 0 || Math.abs(n) === 1;
}

/** Resultado del análisis de un archivo: los px encontrados y los avisos del analizador. */
class FileScan {
  constructor(rel, src) {
    this.rel = rel;
    this.src = src;
    this.hits = [];
    this.warnings = [];
  }

  hit(offset, value) {
    this.hits.push({ offset, value });
  }

  warn(offset, message) {
    this.warnings.push({ offset, message });
  }

  /** Cuenta los px literales de src[start, end). */
  pxInText(start, end) {
    if (end <= start) return;
    const text = this.src.slice(start, end);
    PX.lastIndex = 0;
    for (let m = PX.exec(text); m; m = PX.exec(text))
      if (!allowed(m[0])) this.hit(start + m.index, m[0]);
  }
}

const shorten = (text, max = 40) => (text.length > max ? text.slice(0, max - 1) + '…' : text);
const endOfLine = (s, i) => { const j = s.indexOf('\n', i); return j < 0 ? s.length : j; };

/** Copia de src con los tramos [start, end) en espacios, sin tocar los saltos de línea (conserva línea:columna). */
function blank(src, ranges) {
  const parts = [];
  let at = 0;
  for (const [start, end] of ranges) {
    parts.push(src.slice(at, start), src.slice(start, end).replace(/[^\r\n]/g, ' '));
    at = end;
  }
  parts.push(src.slice(at));
  return parts.join('');
}

// ─── CSS ─────────────────────────────────────────────────────────────────────

/** Cuenta los px de una hoja CSS sin comentarios ni url(…). */
function scanCss(scan) {
  const s = scan.src;
  const masked = [];
  let i = 0;
  while (i < s.length) {
    const c = s[i];
    if (c === '/' && s[i + 1] === '*') {
      let j = s.indexOf('*/', i + 2);
      if (j < 0) { scan.warn(i, 'comentario /* sin cerrar: se ignora hasta el final del archivo'); j = s.length; } else j += 2;
      masked.push([i, j]);
      i = j;
    } else if (c === '"' || c === "'") {
      i = skipCssString(scan, s, i);
    } else if ((c === 'u' || c === 'U') && /^url\(/i.test(s.slice(i, i + 4)) && !/[\w-]/.test(s[i - 1] ?? '')) {
      let j = i + 4;
      while (/\s/.test(s[j] ?? '')) j++;
      if (s[j] === '"' || s[j] === "'") j = skipCssString(scan, s, j);
      const close = s.indexOf(')', j);
      if (close < 0) scan.warn(i, 'url( sin cerrar: se ignora hasta el final del archivo');
      const end = close < 0 ? s.length : close + 1;
      masked.push([i, end]);
      i = end;
    } else i++;
  }
  scan.src = blank(s, masked);
  scan.pxInText(0, scan.src.length);
}

function skipCssString(scan, s, i) {
  const q = s[i];
  let j = i + 1;
  while (j < s.length && s[j] !== q && s[j] !== '\n') j += s[j] === '\\' ? 2 : 1;
  if (s[j] !== q) scan.warn(i, `cadena ${q} sin cerrar en la línea`);
  return j + 1;
}

// ─── C# ──────────────────────────────────────────────────────────────────────

/**
 * Recorre C# desde i y registra los px de sus cadenas. Si stop no es null, se detiene en el
 * primer cierre (de ), ] o }) sin abrir y devuelve su índice; si no, recorre hasta el final.
 */
function scanCs(scan, i, stop) {
  const s = scan.src;
  const start = i;
  let depth = 0;
  while (i < s.length) {
    const c = s[i];
    if (c === '/' && s[i + 1] === '/') { i = endOfLine(s, i); continue; }
    if (c === '/' && s[i + 1] === '*') {
      const j = s.indexOf('*/', i + 2);
      if (j < 0) { scan.warn(i, 'comentario /* sin cerrar: se ignora hasta el final del archivo'); return s.length; }
      i = j + 2;
      continue;
    }
    if (c === '#' && /^[ \t]*$/.test(s.slice(s.lastIndexOf('\n', i - 1) + 1, i))) { i = endOfLine(s, i); continue; }
    if (c === "'") {
      CHAR_LITERAL.lastIndex = i;
      // Un apóstrofo que no forma un carácter de C# es texto de marcado (@<p>…</p>): se salta.
      i = CHAR_LITERAL.test(s) ? CHAR_LITERAL.lastIndex : i + 1;
      continue;
    }
    const str = stringAt(s, i);
    if (str) { i = scanString(scan, str); continue; }
    if (ID_CHAR.test(c)) { i++; while (i < s.length && ID_CHAR.test(s[i])) i++; continue; }
    if (c === '(' || c === '[' || c === '{') depth++;
    else if (c === ')' || c === ']' || c === '}') {
      if (depth === 0 && stop !== null) {
        if (c !== stop) scan.warn(i, `se esperaba '${stop}' para cerrar el C# que empieza aquí y llegó '${c}'`);
        return i;
      }
      if (depth > 0) depth--;
    }
    i++;
  }
  if (stop !== null) scan.warn(start, `falta '${stop}' para cerrar el C# que empieza aquí: se leyó hasta el final del archivo`);
  return s.length;
}

/** Si en i empieza una cadena de C# ("…", @"…", $"…", $@"…", """…""", $$"""…"""), su descripción. */
function stringAt(s, i) {
  let j = i;
  let dollars = 0;
  let verbatim = false;
  for (;;) {
    if (s[j] === '$') { dollars++; j++; } else if (s[j] === '@' && !verbatim) { verbatim = true; j++; } else break;
  }
  if (s[j] !== '"') return null;
  let quotes = 0;
  while (s[j + quotes] === '"') quotes++;
  if (!verbatim && quotes >= 3) return { kind: 'raw', dollars, quotes, open: i, contentStart: j + quotes };
  return { kind: verbatim ? 'verbatim' : 'regular', dollars, open: i, contentStart: j + 1 };
}

/** Recorre una cadena de C# (texto y huecos {…}) y devuelve el índice siguiente a su cierre. */
function scanString(scan, str) {
  const s = scan.src;
  const interpolated = str.dollars > 0;
  let j = str.contentStart;
  let segment = j;
  const flush = end => {
    if (segment === str.contentStart && /^px(?![\w-])/.test(s.slice(segment, segment + 3)))
      scan.hit(str.open, `"px…" (unidad pegada a un número calculado)`);
    scan.pxInText(segment, end);
  };
  const hole = (openAt, exprStart, closeBraces) => {
    const k = scanCs(scan, exprStart, '}');
    if (s.startsWith('px', k + closeBraces) && !ID_CHAR.test(s[k + closeBraces + 2] ?? ''))
      scan.hit(openAt, shorten(s.slice(openAt, k + closeBraces)) + 'px');
    return k + closeBraces;
  };

  if (str.kind === 'raw') {
    const close = '"'.repeat(str.quotes);
    while (j < s.length) {
      if (s.startsWith(close, j)) { flush(j); return j + str.quotes; }
      if (interpolated && s[j] === '{') {
        let run = 0;
        while (s[j + run] === '{') run++;
        if (run >= str.dollars) {
          const openAt = j + run - str.dollars;
          flush(openAt);
          j = hole(openAt, j + run, str.dollars);
          segment = j;
        } else j += run;
        continue;
      }
      j++;
    }
    scan.warn(str.open, `cadena """ sin cerrar: se leyó hasta el final del archivo`);
    flush(j);
    return j;
  }

  while (j < s.length) {
    const c = s[j];
    if (str.kind === 'regular' && c === '\\') { j += 2; continue; }
    if (c === '"') {
      if (str.kind === 'verbatim' && s[j + 1] === '"') { j += 2; continue; }
      flush(j);
      return j + 1;
    }
    if (str.kind === 'regular' && c === '\n') {
      scan.warn(str.open, 'cadena de C# sin cerrar en la línea');
      flush(j);
      return j;
    }
    if (interpolated && (c === '{' || c === '}') && s[j + 1] === c) { j += 2; continue; }
    if (interpolated && c === '{') {
      flush(j);
      j = hole(j, j + 1, 1);
      segment = j;
      continue;
    }
    j++;
  }
  scan.warn(str.open, 'cadena de C# sin cerrar: se leyó hasta el final del archivo');
  flush(j);
  return j;
}

// ─── Razor ───────────────────────────────────────────────────────────────────

const CODE_BLOCK = /(?:code|functions)\s*\{/y;
const CONTROL = new Set(['if', 'for', 'foreach', 'while', 'switch', 'lock', 'using']);
const STYLE_ATTR = /(?<![\w\-:@.])style\s*=\s*/iy;

/** Cuenta los px de un .razor: atributos style del marcado y cadenas del C# que contiene. */
function scanRazor(scan) {
  const comments = [];
  for (let i = scan.src.indexOf('@*'); i >= 0; i = scan.src.indexOf('@*', i)) {
    if (scan.src[i - 1] === '@') { i += 2; continue; }
    let j = scan.src.indexOf('*@', i + 2);
    if (j < 0) { scan.warn(i, 'comentario @* sin cerrar: se ignora hasta el final del archivo'); j = scan.src.length; } else j += 2;
    comments.push([i, j]);
    i = j;
  }
  const s = (scan.src = blank(scan.src, comments));

  let i = 0;
  while (i < s.length) {
    const c = s[i];
    if (c === '<' && s.startsWith('<!--', i)) {
      const j = s.indexOf('-->', i + 4);
      i = j < 0 ? s.length : j + 3;
    } else if (c === '@') {
      i = razorTransition(scan, i, false);
    } else if (c === 's' || c === 'S') {
      STYLE_ATTR.lastIndex = i;
      const m = STYLE_ATTR.exec(s);
      i = m ? scanStyleAttribute(scan, i + m[0].length) : i + 1;
    } else i++;
  }
}

/** Valor de un atributo style: px literales y huecos @(…)px / @expr(…)px. */
function scanStyleAttribute(scan, i) {
  const s = scan.src;
  const q = s[i];
  if (q === '@') return razorTransition(scan, i, true);
  if (q !== '"' && q !== "'") return i;
  let j = i + 1;
  let segment = j;
  while (j < s.length && s[j] !== q) {
    if (s[j] === '@') {
      scan.pxInText(segment, j);
      j = razorTransition(scan, j, true);
      segment = j;
    } else j++;
  }
  scan.pxInText(segment, j);
  if (j >= s.length) scan.warn(i, `atributo style sin comilla de cierre ${q}`);
  return j + 1;
}

/** Transición de Razor en i (s[i] === '@'): bloque de C#, expresión o directiva. Devuelve dónde sigue el marcado. */
function razorTransition(scan, i, inStyle) {
  const s = scan.src;
  const next = s[i + 1] ?? '';
  if (next === '@') return i + 2;
  if (ID_CHAR.test(s[i - 1] ?? '') && ID_CHAR.test(next)) return i + 1; // correo: texto, no C#
  CODE_BLOCK.lastIndex = i + 1;
  const block = CODE_BLOCK.exec(s);
  if (block) return scanCs(scan, i + 1 + block[0].length, '}') + 1;
  if (next === '{') return scanCs(scan, i + 2, '}') + 1;
  const pxAfter = last => {
    if (inStyle && s.startsWith('px', last + 1) && !ID_CHAR.test(s[last + 3] ?? ''))
      scan.hit(i, shorten(s.slice(i, last + 1)) + 'px');
  };
  if (next === '(') {
    const k = scanCs(scan, i + 2, ')');
    pxAfter(k);
    return k + 1;
  }
  if (!ID_START.test(next)) return i + 1;
  let j = i + 1;
  while (j < s.length && ID_CHAR.test(s[j])) j++;
  if (CONTROL.has(s.slice(i + 1, j))) {
    let k = j;
    while (s[k] === ' ' || s[k] === '\t') k++;
    return s[k] === '(' ? scanCs(scan, k + 1, ')') + 1 : j;
  }
  for (;;) {
    if (s[j] === '.' && ID_START.test(s[j + 1] ?? '')) { j++; while (j < s.length && ID_CHAR.test(s[j])) j++; }
    else if (s[j] === '(') j = scanCs(scan, j + 1, ')') + 1;
    else if (s[j] === '[') j = scanCs(scan, j + 1, ']') + 1;
    else break;
  }
  pxAfter(j - 1);
  return j;
}

// ─── Archivos ────────────────────────────────────────────────────────────────

const kindOf = rel => (rel.endsWith('.css') ? 'css' : rel.endsWith('.razor') ? 'razor' : rel.endsWith('.cs') ? 'cs' : null);

function isExcluded(rel) {
  const parts = rel.split('/');
  return parts.includes('bin') || parts.includes('obj') || EXCLUDED_PREFIXES.some(p => rel.startsWith(p));
}

/** Rutas (relativas a Kmila.Shared, con /) de todos los archivos que se revisan, ordenadas. */
function listFiles(shared) {
  const files = new Set();
  const cssDir = path.join(shared, 'wwwroot', 'css');
  if (fs.existsSync(cssDir))
    for (const name of fs.readdirSync(cssDir)) if (name.endsWith('.css')) files.add(`wwwroot/css/${name}`);
  if (fs.existsSync(path.join(shared, 'wwwroot', 'app.css'))) files.add('wwwroot/app.css');

  const walk = rel => {
    for (const entry of fs.readdirSync(path.join(shared, rel), { withFileTypes: true })) {
      const child = rel ? `${rel}/${entry.name}` : entry.name;
      if (entry.isDirectory()) { if (!isExcluded(`${child}/`)) walk(child); continue; }
      if (isExcluded(child)) continue;
      if (child.endsWith('.razor.css') || child.endsWith('.razor') || child.endsWith('.cs')) files.add(child);
    }
  };
  walk('');
  return [...files].sort(ordinal);
}

function ordinal(a, b) { return a < b ? -1 : a > b ? 1 : 0; }

function readSource(abs, rel) {
  try {
    return fs.readFileSync(abs, 'utf8').replace(/^﻿/, '');
  } catch (e) {
    throw new Error(`no se pudo leer ${SHARED_REL}/${rel}: ${e.message}`, { cause: e });
  }
}

/** Analiza un archivo y devuelve sus px con línea, columna y la línea de código. */
function scanFile(shared, rel) {
  const original = readSource(path.join(shared, rel), rel);
  const scan = new FileScan(rel, original);
  const kind = kindOf(rel);
  if (kind === 'css') scanCss(scan);
  else if (kind === 'razor') scanRazor(scan);
  else scanCs(scan, 0, null);

  const lineStarts = [0];
  for (let i = original.indexOf('\n'); i >= 0; i = original.indexOf('\n', i + 1)) lineStarts.push(i + 1);
  const locate = offset => {
    let lo = 0;
    let hi = lineStarts.length - 1;
    while (lo < hi) { const mid = (lo + hi + 1) >> 1; if (lineStarts[mid] <= offset) lo = mid; else hi = mid - 1; }
    const end = lo + 1 < lineStarts.length ? lineStarts[lo + 1] - 1 : original.length;
    return { line: lo + 1, col: offset - lineStarts[lo] + 1, text: original.slice(lineStarts[lo], end).replace(/\r$/, '') };
  };
  const seen = new Set();
  const hits = scan.hits
    .filter(h => !seen.has(h.offset) && seen.add(h.offset))
    .sort((a, b) => a.offset - b.offset)
    .map(h => ({ ...locate(h.offset), value: h.value }));
  const warnings = scan.warnings.map(w => ({ ...locate(w.offset), message: w.message }));
  return { rel, hits, warnings };
}

/** Recorta la línea alrededor de la columna para la salida. */
function excerpt(text, col, width = 110) {
  const lead = text.length - text.trimStart().length;
  const trimmed = text.trim();
  const at = Math.max(0, col - 1 - lead);
  if (trimmed.length <= width) return trimmed;
  const from = Math.max(0, Math.min(at - Math.floor(width / 3), trimmed.length - width));
  return (from > 0 ? '…' : '') + trimmed.slice(from, from + width) + (from + width < trimmed.length ? '…' : '');
}

const hitLine = (rel, h) => `    ${SHARED_REL}/${rel}:${h.line}:${h.col}  ${h.value}  │ ${excerpt(h.text, h.col)}`;

// ─── Línea base ──────────────────────────────────────────────────────────────

function loadBaseline() {
  if (!fs.existsSync(BASELINE_PATH))
    throw new UsageError(`no existe la línea base ${path.relative(process.cwd(), BASELINE_PATH)}; créala con --update (sobre el estado que quieras fijar, p. ej. con --root).`);
  let data;
  try {
    data = JSON.parse(fs.readFileSync(BASELINE_PATH, 'utf8').replace(/^﻿/, ''));
  } catch (e) {
    throw new UsageError(`la línea base ${BASELINE_PATH} no es JSON válido: ${e.message}; regénérala con --update.`);
  }
  if (!data || typeof data.files !== 'object')
    throw new UsageError(`la línea base ${BASELINE_PATH} no tiene el objeto "files" ({ "<ruta>": <conteo> }); regénérala con --update.`);
  return data;
}

function rootLabel(shared) {
  try {
    const rev = execFileSync('git', ['-C', shared, 'describe', '--tags', '--always', '--dirty'], { encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe'] }).trim();
    return `${SHARED_REL} @ ${rev}`;
  } catch (e) {
    // Sin git (p. ej. una copia extraída con git archive): la etiqueta queda sin revisión y se avisa.
    console.log(`aviso: no se pudo leer la revisión de git de ${shared} (${String(e.stderr || e.message).trim().split('\n')[0]}); "root" queda sin revisión: edítalo si quieres anotarla.`);
    return SHARED_REL;
  }
}

function writeBaseline(shared, counts) {
  const files = {};
  for (const rel of Object.keys(counts).sort(ordinal)) if (counts[rel] > 0) files[rel] = counts[rel];
  const data = { generated: new Date().toISOString(), root: rootLabel(shared), files };
  fs.writeFileSync(BASELINE_PATH, JSON.stringify(data, null, 2) + '\n');
  return data;
}

/** Líneas agregadas o cambiadas del archivo según git diff HEAD, o el motivo por el que no se pudo saber. */
function changedLines(abs) {
  let out;
  try {
    out = execFileSync('git', ['-C', path.dirname(abs), 'diff', '--unified=0', '--no-color', 'HEAD', '--', path.basename(abs)],
      { encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe'], maxBuffer: 64 * 1024 * 1024 });
  } catch (e) {
    return { error: String(e.stderr || e.message).trim().split('\n')[0] };
  }
  const lines = new Set();
  for (const m of out.matchAll(/^@@ -\S+ \+(\d+)(?:,(\d+))? @@/gm)) {
    const from = Number(m[1]);
    const count = m[2] === undefined ? 1 : Number(m[2]);
    for (let l = from; l < from + count; l++) lines.add(l);
  }
  return { lines };
}

// ─── Principal ───────────────────────────────────────────────────────────────

class UsageError extends Error {}

const USAGE = `uso: node Tests/ui/fixed_sizes.mjs [--root <dir>] [--update [--allow-increase]] [--list <ruta relativa a ${SHARED_REL}>]`;

function parseArgs(argv) {
  const opts = { update: false, allowIncrease: false, list: null, root: path.resolve(SCRIPT_DIR, '..', '..') };
  for (let i = 0; i < argv.length; i++) {
    const a = argv[i];
    if (a === '--update') opts.update = true;
    else if (a === '--allow-increase') opts.allowIncrease = true;
    else if (a === '--list' || a === '--root') {
      const v = argv[++i];
      if (!v || v.startsWith('--')) throw new UsageError(`${a} necesita un valor.\n${USAGE}`);
      if (a === '--list') opts.list = v; else opts.root = path.resolve(v);
    } else if (a === '--help' || a === '-h') { console.log(USAGE); process.exit(0); }
    else throw new UsageError(`opción desconocida: ${a}\n${USAGE}`);
  }
  if (opts.allowIncrease && !opts.update) throw new UsageError(`--allow-increase solo tiene sentido con --update.\n${USAGE}`);
  return opts;
}

function main() {
  const opts = parseArgs(process.argv.slice(2));
  const shared = path.join(opts.root, SHARED_REL);
  if (!fs.existsSync(shared)) throw new UsageError(`no existe ${shared}; --root debe ser la carpeta que contiene ${SHARED_REL}.`);

  const files = listFiles(shared);

  if (opts.list) {
    const rel = opts.list.replaceAll('\\', '/').replace(new RegExp(`^(?:\\./)?(?:${SHARED_REL}/)?`), '');
    if (!files.includes(rel)) {
      const why = fs.existsSync(path.join(shared, rel))
        ? 'existe, pero no se revisa (no es wwwroot/css/*.css, wwwroot/app.css, *.razor.css, *.razor ni *.cs, o está excluido)'
        : 'no existe';
      throw new UsageError(`${SHARED_REL}/${rel} ${why}. Pasa la ruta relativa a ${SHARED_REL}, p. ej. --list Components/StatusBar.razor.css`);
    }
    const { hits, warnings } = scanFile(shared, rel);
    const base = fs.existsSync(BASELINE_PATH) ? loadBaseline().files[rel] ?? 0 : null;
    console.log(`${SHARED_REL}/${rel}: ${hits.length} px${base === null ? '' : ` (línea base: ${base})`}`);
    for (const h of hits) console.log(hitLine(rel, h));
    for (const w of warnings) console.log(`  aviso ${SHARED_REL}/${rel}:${w.line}:${w.col}: ${w.message}`);
    return 0;
  }

  const scans = files.map(rel => scanFile(shared, rel));
  const counts = Object.fromEntries(scans.map(r => [r.rel, r.hits.length]));
  const byRel = new Map(scans.map(r => [r.rel, r]));
  const kinds = { css: 0, 'razor.css': 0, razor: 0, cs: 0 };
  for (const rel of files) kinds[rel.endsWith('.razor.css') ? 'razor.css' : kindOf(rel)]++;
  const total = Object.values(counts).reduce((a, b) => a + b, 0);

  console.log(`fixed_sizes · regla 29 (sin tamaños fijos en la UI)`);
  console.log(`raíz: ${shared}`);
  console.log(`archivos revisados: ${files.length} (css ${kinds.css}, razor.css ${kinds['razor.css']}, razor ${kinds.razor}, cs ${kinds.cs})`);

  const creating = opts.update && !fs.existsSync(BASELINE_PATH);
  if (creating) console.log(`no hay línea base: se crea ${BASELINE_PATH} con el estado actual.`);
  const baseline = creating ? { files: {} } : loadBaseline();
  if (baseline.root) console.log(`línea base: ${path.relative(process.cwd(), BASELINE_PATH)} (${baseline.root}, ${baseline.generated})`);
  const base = baseline.files;
  const baseTotal = Object.values(base).reduce((a, b) => a + b, 0);
  const all = [...new Set([...Object.keys(base), ...files])].sort(ordinal);
  const increased = creating ? [] : all.filter(rel => (counts[rel] ?? 0) > (base[rel] ?? 0));
  const decreased = all.filter(rel => (counts[rel] ?? 0) < (base[rel] ?? 0));
  const delta = rel => { const d = (counts[rel] ?? 0) - (base[rel] ?? 0); return d > 0 ? `+${d}` : `−${-d}`; };
  const summary = rel => `${rel}: base ${base[rel] ?? 0} → ahora ${counts[rel] ?? 0} (${delta(rel)})${rel in counts ? '' : ' [ya no existe o ya no se revisa]'}${rel in base ? '' : ' [no está en la línea base: debe quedar en 0]'}`;

  const warnings = scans.flatMap(r => r.warnings.map(w => `  ${SHARED_REL}/${r.rel}:${w.line}:${w.col}: ${w.message}`));
  if (warnings.length) {
    console.log(`\navisos del analizador (${warnings.length}; el conteo de esos archivos puede quedar corto, revisa el código):`);
    for (const w of warnings) console.log(w);
  }

  if (opts.update) {
    if (increased.length && !opts.allowIncrease) {
      console.log(`\nNO se actualizó la línea base: ${increased.length} archivo(s) tienen más px que la línea base:`);
      for (const rel of increased) console.log(`  ${summary(rel)}`);
      console.log(`Qué hacer: ${RULE_HINT} Si el aumento es intencional y aprobado, repite con --update --allow-increase.`);
      return 1;
    }
    const written = writeBaseline(shared, counts);
    if (increased.length) {
      console.log(`\nATENCIÓN: se aceptó un aumento de px con --allow-increase en ${increased.length} archivo(s):`);
      for (const rel of increased) console.log(`  ${summary(rel)}`);
    }
    for (const rel of decreased) console.log(`  bajó: ${summary(rel)}`);
    console.log(`\nlínea base escrita en ${BASELINE_PATH}: ${Object.keys(written.files).length} archivo(s) con px; total ${baseTotal} → ${total}.`);
    return 0;
  }

  if (increased.length) {
    console.log(`\nFALLA: ${increased.length} archivo(s) tienen más px que su línea base (todo archivo nuevo o migrado debe quedar en 0):`);
    for (const rel of increased) {
      console.log(`\n  ${summary(rel)}`);
      const hits = byRel.get(rel).hits;
      if (!(rel in base)) { for (const h of hits) console.log(hitLine(rel, h)); continue; }
      const changed = changedLines(path.join(shared, rel));
      const onChanged = changed.lines ? hits.filter(h => changed.lines.has(h.line)) : [];
      if (onChanged.length) {
        console.log(`    px en líneas agregadas o cambiadas según git diff HEAD (${onChanged.length} de ${hits.length}; todos con --list ${rel}):`);
        for (const h of onChanged) console.log(hitLine(rel, h));
      } else {
        const why = changed.error ? `git diff no disponible: ${changed.error}` : 'git diff HEAD no muestra cambios con px en el archivo';
        console.log(`    no se puede saber cuáles son nuevos solo con el conteo (${why}); estos son los ${hits.length}:`);
        for (const h of hits) console.log(hitLine(rel, h));
      }
    }
    console.log(`\nQué hacer: ${RULE_HINT}`);
  }

  if (decreased.length) {
    console.log(`\nbajaron (bien), ${decreased.length} archivo(s):`);
    for (const rel of decreased) console.log(`  ${summary(rel)}`);
    if (!increased.length) console.log(`  → fija la mejora con: node Tests/ui/fixed_sizes.mjs --update`);
  }

  console.log(`\ntotal: base ${baseTotal} → ahora ${total} (${total - baseTotal >= 0 ? '+' : '−'}${Math.abs(total - baseTotal)})`);
  console.log(increased.length ? 'resultado: FALLA (subieron px)' : 'resultado: OK (ningún archivo subió)');
  return increased.length ? 1 : 0;
}

try {
  process.exitCode = main();
} catch (e) {
  if (e instanceof UsageError) {
    console.error(`fixed_sizes: ${e.message}`);
  } else {
    console.error(`fixed_sizes: error inesperado: ${e.message}`);
    console.error(e.stack);
  }
  process.exitCode = 2;
}
