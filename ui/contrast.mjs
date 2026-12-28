#!/usr/bin/env node
// Contraste WCAG 2.x de los tokens de color de Kmila, en tema claro y oscuro.
//
//   node Tests/ui/contrast.mjs                     lee App/Kmila/Kmila.Shared/wwwroot/css/tokens.css
//   node Tests/ui/contrast.mjs --file <tokens.css> otro archivo de tokens
//   node Tests/ui/contrast.mjs --json              resultado en JSON (mismo código de salida)
//
// Tema claro = declaraciones de los bloques `:root` y `:root, [data-bs-theme="light"]`;
// tema oscuro = lo anterior más el bloque `[data-bs-theme="dark"]`, que sobrescribe.
// Resuelve var(--x) y var(--x, respaldo); entiende #hex (3/4/6/8), rgb()/rgba() (comas o
// espacios y / alfa), oklch(L C H [/ a]), color-mix(in oklch|oklab|srgb, A p%, B) y transparent.
// OKLCH → sRGB lineal con las matrices de Björn Ottosson, recorte a la gama sRGB, luminancia
// relativa WCAG 2.x. Un color con alfa se compone sobre el fondo del par antes de medir.
// Los pares están en PAIRS (abajo): edítalos ahí. Sale con 1 si algún par no llega a su mínimo
// o usa un token no definido; con 2 si el archivo no se puede leer o no tiene bloques de tema.
// Sin dependencias: solo Node.

import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const SCRIPT_DIR = path.dirname(fileURLToPath(import.meta.url));
const DEFAULT_FILE = path.resolve(SCRIPT_DIR, '..', '..', 'App/Kmila/Kmila.Shared/wwwroot/css/tokens.css');

// ─── Pares (edítalos aquí) ───────────────────────────────────────────────────
// fg: token de primer plano; bg: capas de fondo de arriba abajo (la última debe ser opaca).

const TEXT = { min: 4.5, kind: 'texto' };
const GRAPHIC = { min: 3, kind: 'gráfico' };
const over = (fgs, bgs, req) => fgs.flatMap(fg => bgs.map(bg => ({ fg, bg: [bg], ...req })));

const PAIRS = [
  ...over(['--text', '--text-2', '--text-3'], ['--rail', '--canvas', '--panel', '--raised'], TEXT),
  { fg: '--accent-ink', bg: ['--accent'], ...TEXT },
  ...over(['--accent-text'], ['--canvas', '--panel'], TEXT),
  ...over(['--ok', '--warn', '--err'], ['--canvas', '--panel'], TEXT),
  { fg: '--warn', bg: ['--warn-bg', '--panel'], ...TEXT },
  ...over(['--tk-kw', '--tk-type', '--tk-str', '--tk-num', '--tk-fn', '--tk-com'], ['--canvas'], TEXT),
  ...over(['--edge'], ['--canvas', '--panel', '--raised'], GRAPHIC),
  ...over(['--focus'], ['--canvas', '--panel'], GRAPHIC),
  ...over(['--accent'], ['--canvas', '--panel'], GRAPHIC),
  ...over(['--wv-in', '--wv-out', '--wv-int', '--wv-clk'], ['--canvas'], GRAPHIC),
  // Diagrama (UI2-I4): celdas sin paleta (--schematic-cell-bg = --surface-2, su texto = --text-strong),
  // nombres de puertos y de redes sobre el lienzo. Los colores calculados los mide ColorContrastTests.
  ...over(['--text-strong', '--text-muted'], ['--surface-2', '--canvas'], TEXT),
];

// ─── Lectura de tokens.css ───────────────────────────────────────────────────

class UsageError extends Error {}
/** Un par que no se puede medir (token no definido, color no reconocido, ciclo…): falla con este motivo y qué hacer. */
class TokenError extends Error {
  constructor(message, hint = 'corrige el valor del token para que sea un color que se pueda medir') {
    super(message);
    this.hint = hint;
  }
}

/** Copia del CSS sin comentarios (los saltos de línea se conservan para dar la línea). */
function stripComments(src) {
  let out = '';
  let i = 0;
  while (i < src.length) {
    const c = src[i];
    if (c === '"' || c === "'") {
      const j = endOfString(src, i);
      out += src.slice(i, j);
      i = j;
    } else if (c === '/' && src[i + 1] === '*') {
      const j = src.indexOf('*/', i + 2);
      const end = j < 0 ? src.length : j + 2;
      out += src.slice(i, end).replace(/[^\n]/g, ' ');
      i = end;
    } else {
      out += c;
      i++;
    }
  }
  return out;
}

function endOfString(s, i) {
  const q = s[i];
  let j = i + 1;
  while (j < s.length && s[j] !== q && s[j] !== '\n') j += s[j] === '\\' ? 2 : 1;
  return j + 1;
}

const normalizeSelector = sel => sel.split(',')
  .map(part => part.trim().replace(/\s+/g, ' ').replace(/\[\s*([\w-]+)\s*=\s*["']?([^"'\]]*)["']?\s*\]/g, '[$1=$2]'))
  .sort()
  .join(', ');

const LIGHT_SELECTORS = new Set([':root', ':root, [data-bs-theme=light]']);
const DARK_SELECTORS = new Set(['[data-bs-theme=dark]', ':root[data-bs-theme=dark]']);

/** Reglas de nivel superior (las de @media, @font-face, etc. se saltan) con sus declaraciones --*. */
function parseRules(src) {
  const s = stripComments(src.replace(/^﻿/, ''));
  const lineAt = offset => s.slice(0, offset).split('\n').length;
  const rules = [];
  let i = 0;
  while (i < s.length) {
    while (/\s/.test(s[i] ?? '')) i++;
    if (i >= s.length) break;
    let j = i;
    let paren = 0;
    while (j < s.length) {
      const c = s[j];
      if (c === '"' || c === "'") { j = endOfString(s, j); continue; }
      if (c === '(') paren++;
      else if (c === ')') paren--;
      else if (paren === 0 && (c === '{' || c === ';')) break;
      j++;
    }
    if (j >= s.length) break;
    const prelude = s.slice(i, j).trim();
    if (s[j] === ';') { i = j + 1; continue; }
    let depth = 0;
    let k = j;
    for (; k < s.length; k++) {
      const c = s[k];
      if (c === '"' || c === "'") { k = endOfString(s, k) - 1; continue; }
      if (c === '{') depth++;
      else if (c === '}' && --depth === 0) break;
    }
    if (!prelude.startsWith('@')) rules.push({ selector: normalizeSelector(prelude), line: lineAt(i), decls: declarations(s, j + 1, k, lineAt) });
    i = k + 1;
  }
  return rules;
}

function declarations(s, start, end, lineAt) {
  const decls = [];
  let from = start;
  let paren = 0;
  for (let i = start; i <= end; i++) {
    const c = s[i];
    if (c === '"' || c === "'") { i = endOfString(s, i) - 1; continue; }
    if (c === '(') paren++;
    else if (c === ')') paren--;
    else if ((c === ';' && paren === 0) || i === end) {
      const text = s.slice(from, i);
      const colon = text.indexOf(':');
      const name = colon < 0 ? '' : text.slice(0, colon).trim();
      if (name.startsWith('--')) {
        const value = text.slice(colon + 1).replace(/!important\s*$/i, '').trim().replace(/\s+/g, ' ');
        decls.push({ name, value, line: lineAt(from + text.length - text.trimStart().length) });
      }
      from = i + 1;
    }
  }
  return decls;
}

/** Los dos temas: nombre → { value, line } (la última declaración gana). */
function themes(rules) {
  const light = rules.filter(r => LIGHT_SELECTORS.has(r.selector));
  const dark = rules.filter(r => DARK_SELECTORS.has(r.selector));
  const table = blocks => {
    const map = new Map();
    for (const r of blocks) for (const d of r.decls) map.set(d.name, d);
    return map;
  };
  return {
    light: { label: 'claro', blocks: light, tokens: table(light), scope: '`:root` ni en `:root, [data-bs-theme="light"]`' },
    dark: { label: 'oscuro', blocks: [...light, ...dark], darkBlocks: dark, tokens: table([...light, ...dark]), scope: '`:root`, en `:root, [data-bs-theme="light"]` ni en `[data-bs-theme="dark"]`' },
  };
}

// ─── Resolución de var() ─────────────────────────────────────────────────────

/** Índice del ')' que cierra el '(' en open. */
function closeParen(s, open) {
  let depth = 0;
  for (let i = open; i < s.length; i++) {
    if (s[i] === '(') depth++;
    else if (s[i] === ')' && --depth === 0) return i;
  }
  return -1;
}

/** Parte s en comas de nivel superior. */
function splitTop(s, sep = ',') {
  const parts = [];
  let depth = 0;
  let from = 0;
  for (let i = 0; i < s.length; i++) {
    if (s[i] === '(') depth++;
    else if (s[i] === ')') depth--;
    else if (s[i] === sep && depth === 0) { parts.push(s.slice(from, i).trim()); from = i + 1; }
  }
  parts.push(s.slice(from).trim());
  return parts;
}

function resolveToken(theme, file, name, chain = []) {
  if (chain.includes(name)) throw new TokenError(`ciclo de var(): ${[...chain, name].join(' → ')}`, 'rompe el ciclo: uno de esos tokens debe tener un color, no otro var()');
  const decl = theme.tokens.get(name);
  if (!decl) {
    const via = chain.length ? ` (referenciado desde ${chain.at(-1)})` : '';
    throw new TokenError(`token no definido ${name}${via}: no se declara en ${theme.scope} de ${file}`,
      `decláralo en ${path.basename(file)} o corrige PAIRS en Tests/ui/contrast.mjs`);
  }
  return substitute(theme, file, decl.value, [...chain, name]);
}

function substitute(theme, file, value, chain) {
  let out = value;
  for (let at = out.indexOf('var('); at >= 0; at = out.indexOf('var(')) {
    const close = closeParen(out, at + 3);
    if (close < 0) throw new TokenError(`var( sin cerrar en el valor de ${chain.at(-1)}: "${value}"`);
    const [ref, ...rest] = splitTop(out.slice(at + 4, close));
    const fallback = rest.length ? rest.join(',') : null;
    let replacement;
    if (theme.tokens.has(ref) || fallback === null) replacement = resolveToken(theme, file, ref, chain);
    else replacement = substitute(theme, file, fallback, chain);
    out = out.slice(0, at) + replacement + out.slice(close + 1);
  }
  return out.trim();
}

// ─── Color ───────────────────────────────────────────────────────────────────

const srgbToLinear = c => (Math.abs(c) <= 0.04045 ? c / 12.92 : Math.sign(c) * ((Math.abs(c) + 0.055) / 1.055) ** 2.4);
const linearToSrgb = c => (Math.abs(c) <= 0.0031308 ? c * 12.92 : Math.sign(c) * (1.055 * Math.abs(c) ** (1 / 2.4) - 0.055));

// Matrices de Björn Ottosson (https://bottosson.github.io/posts/oklab/).
function linearSrgbToOklab([r, g, b]) {
  const l = Math.cbrt(0.4122214708 * r + 0.5363433185 * g + 0.0514459929 * b);
  const m = Math.cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b);
  const s = Math.cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);
  return [
    0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s,
    1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s,
    0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s,
  ];
}

function oklabToLinearSrgb([L, a, b]) {
  const l = (L + 0.3963377774 * a + 0.2158037573 * b) ** 3;
  const m = (L - 0.1055613458 * a - 0.0638541728 * b) ** 3;
  const s = (L - 0.0894841775 * a - 1.2914855480 * b) ** 3;
  return [
    4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s,
    -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s,
    -0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s,
  ];
}

const ACHROMATIC = 1e-4;

/** Color en sRGB con gamma (sin recortar) y alfa. */
class Color {
  constructor(rgb, alpha = 1) {
    this.rgb = rgb;
    this.alpha = alpha;
  }

  static fromOklch(L, C, H, alpha) {
    const h = (H * Math.PI) / 180;
    return Color.fromOklab([L, C * Math.cos(h), C * Math.sin(h)], alpha);
  }

  static fromOklab(lab, alpha) {
    return new Color(oklabToLinearSrgb(lab).map(linearToSrgb), alpha);
  }

  oklab() { return linearSrgbToOklab(this.rgb.map(srgbToLinear)); }

  oklch() {
    const [L, a, b] = this.oklab();
    const C = Math.hypot(a, b);
    return [L, C, C < ACHROMATIC ? null : ((Math.atan2(b, a) * 180) / Math.PI + 360) % 360];
  }

  get outOfGamut() { return this.rgb.some(c => c < -1e-4 || c > 1 + 1e-4); }

  /** Canales recortados a [0, 1] (la gama sRGB). */
  clipped() { return this.rgb.map(c => Math.min(1, Math.max(0, c))); }

  /** Luminancia relativa WCAG 2.x. */
  luminance() {
    const [r, g, b] = this.clipped().map(srgbToLinear);
    return 0.2126 * r + 0.7152 * g + 0.0722 * b;
  }

  /** Este color compuesto sobre un fondo opaco (en sRGB con gamma, como el navegador). */
  over(bg) {
    const fg = this.clipped();
    const back = bg.clipped();
    return new Color(fg.map((c, i) => c * this.alpha + back[i] * (1 - this.alpha)), 1);
  }

  hex() {
    const byte = c => Math.round(Math.min(1, Math.max(0, c)) * 255).toString(16).padStart(2, '0');
    return '#' + this.clipped().map(byte).join('') + (this.alpha < 1 ? byte(this.alpha) : '');
  }
}

const NAMED = { transparent: new Color([0, 0, 0], 0), black: new Color([0, 0, 0]), white: new Color([1, 1, 1]) };

function parseNumber(token, what, percentScale = 1) {
  const m = /^(-?\d*\.?\d+(?:e-?\d+)?)(%|deg)?$/i.exec(token ?? '');
  if (!m) throw new TokenError(`${what}: "${token}" no es un número`);
  const n = Number(m[1]);
  return m[2] === '%' ? (n / 100) * percentScale : n;
}

function parseAlpha(token) {
  return token === undefined ? 1 : Math.min(1, Math.max(0, parseNumber(token, 'alfa')));
}

/** Argumentos de rgb()/oklch(): "a b c / d" o "a, b, c, d" → [a, b, c, alfa?]. */
function channelArgs(body) {
  const [main, alpha] = body.split('/').map(t => t.trim());
  const parts = main.includes(',') ? main.split(',').map(t => t.trim()) : main.split(/\s+/);
  if (alpha !== undefined) parts.push(alpha);
  return parts;
}

function parseColor(text) {
  const v = text.trim().toLowerCase();
  if (NAMED[v]) return NAMED[v];
  if (v.startsWith('#')) {
    const h = v.slice(1);
    if (!/^[0-9a-f]+$/.test(h) || ![3, 4, 6, 8].includes(h.length)) throw new TokenError(`"${text}" no es un color hex válido (#rgb, #rgba, #rrggbb o #rrggbbaa)`);
    const full = h.length <= 4 ? [...h].map(c => c + c).join('') : h;
    const bytes = full.match(/../g).map(x => parseInt(x, 16) / 255);
    return new Color(bytes.slice(0, 3), bytes[3] ?? 1);
  }
  const fn = /^([a-z-]+)\((.*)\)$/s.exec(v);
  if (!fn) throw new TokenError(`"${text}" no es un color reconocido (se aceptan #hex, rgb(), rgba(), oklch(), color-mix(), transparent, white, black)`);
  const [, name, body] = fn;
  if (name === 'rgb' || name === 'rgba') {
    const args = channelArgs(body);
    if (args.length < 3 || args.length > 4) throw new TokenError(`${name}() necesita 3 canales y un alfa opcional: "${text}"`);
    return new Color(args.slice(0, 3).map(t => parseNumber(t, `${name}() canal`, 255) / 255), parseAlpha(args[3]));
  }
  if (name === 'oklch') {
    const args = channelArgs(body);
    if (args.length < 3 || args.length > 4) throw new TokenError(`oklch() necesita L C H y un alfa opcional: "${text}"`);
    const num = (t, what, scale) => (t === 'none' ? 0 : parseNumber(t, what, scale));
    return Color.fromOklch(num(args[0], 'oklch() L', 1), num(args[1], 'oklch() C', 0.4), num(args[2], 'oklch() H'), parseAlpha(args[3]));
  }
  if (name === 'color-mix') return parseColorMix(text, body);
  throw new TokenError(`función de color no soportada ${name}(): "${text}"`, `usa uno de los formatos soportados o agrega ${name}() a parseColor en Tests/ui/contrast.mjs`);
}

/** color-mix(in <espacio>, A [p%], B [q%]) según CSS Color 5 (alfa premultiplicado, tono por el arco corto). */
function parseColorMix(text, body) {
  const [space, ...colors] = splitTop(body);
  const m = /^in\s+(oklch|oklab|srgb)(?:\s+shorter\s+hue)?$/.exec(space);
  if (!m) throw new TokenError(`color-mix: espacio no soportado "${space}" en "${text}" (se aceptan in oklch, in oklab, in srgb)`);
  if (colors.length !== 2) throw new TokenError(`color-mix necesita dos colores: "${text}"`);
  const parsed = colors.map(c => {
    const pm = /^(.*?)\s+(-?\d*\.?\d+)%$/s.exec(c) ?? /^(-?\d*\.?\d+)%\s+(.*)$/s.exec(c);
    if (!pm) return { color: parseColor(c), p: null };
    const [colorText, pct] = /%$/.test(c) ? [pm[1], pm[2]] : [pm[2], pm[1]];
    return { color: parseColor(colorText), p: Number(pct) / 100 };
  });
  let [p1, p2] = parsed.map(x => x.p);
  if (p1 === null && p2 === null) { p1 = 0.5; p2 = 0.5; } else if (p1 === null) p1 = 1 - p2; else if (p2 === null) p2 = 1 - p1;
  const sum = p1 + p2;
  if (!(sum > 0)) throw new TokenError(`color-mix: los porcentajes suman 0 en "${text}"`);
  const alphaScale = Math.min(sum, 1);
  const t = p2 / sum;
  const [a, b] = parsed.map(x => x.color);
  const alpha = a.alpha * (1 - t) + b.alpha * t;
  const premix = (x, y) => (alpha === 0 ? 0 : (x * a.alpha * (1 - t) + y * b.alpha * t) / alpha);

  if (m[1] === 'srgb')
    return new Color(a.rgb.map((c, i) => premix(c, b.rgb[i])), alpha * alphaScale);
  if (m[1] === 'oklab') {
    const [la, lb] = [a.oklab(), b.oklab()];
    return Color.fromOklab(la.map((c, i) => premix(c, lb[i])), alpha * alphaScale);
  }
  const [[L1, C1, H1], [L2, C2, H2]] = [a.oklch(), b.oklch()];
  let h1 = H1 ?? H2 ?? 0;
  let h2 = H2 ?? H1 ?? 0;
  if (h2 - h1 > 180) h1 += 360; else if (h1 - h2 > 180) h2 += 360;
  return Color.fromOklch(premix(L1, L2), premix(C1, C2), h1 * (1 - t) + h2 * t, alpha * alphaScale);
}

// ─── Medición ────────────────────────────────────────────────────────────────

const ratioOf = (x, y) => {
  const [hi, lo] = [x.luminance(), y.luminance()].sort((p, q) => q - p);
  return (hi + 0.05) / (lo + 0.05);
};

function measure(theme, file, pair) {
  const base = { fg: pair.fg, bg: pair.bg.join(' sobre '), min: pair.min, kind: pair.kind };
  const tokenInfo = name => {
    const value = resolveToken(theme, file, name);
    let color;
    try {
      color = parseColor(value);
    } catch (e) {
      if (!(e instanceof TokenError)) throw e;
      throw new TokenError(`${name} = ${value} (${path.basename(file)}:${theme.tokens.get(name).line}): ${e.message}`, e.hint);
    }
    return { name, value, color, line: theme.tokens.get(name).line };
  };
  try {
    const fg = tokenInfo(pair.fg);
    const layers = pair.bg.map(tokenInfo);
    const bottom = layers.at(-1);
    if (bottom.color.alpha < 1)
      throw new TokenError(`el fondo de abajo ${bottom.name} (${bottom.color.hex()}, ${path.basename(file)}:${bottom.line}) no es opaco (alfa ${bottom.color.alpha.toFixed(2)})`,
        'agrega al par en PAIRS la capa opaca sobre la que se pinta, o haz opaco el token');
    let bg = bottom.color;
    for (const layer of layers.slice(0, -1).reverse()) bg = layer.color.over(bg);
    const fgSolid = fg.color.alpha < 1 ? fg.color.over(bg) : fg.color;
    const ratio = ratioOf(fgSolid, bg);
    const describe = t => `${t.name} = ${t.value} → ${t.color.hex()}${t.color.outOfGamut ? ' (fuera de la gama sRGB: recortado)' : ''} (${path.basename(file)}:${t.line})`;
    const ok = ratio >= pair.min;
    return {
      ...base,
      fgHex: fgSolid.hex() + (fg.color.alpha < 1 ? ` (${fg.color.hex()})` : ''),
      bgHex: bg.hex() + (layers.length > 1 ? ` (${layers.map(l => l.color.hex()).join(' sobre ')})` : ''),
      clipped: [fg, ...layers].some(t => t.color.outOfGamut),
      ratio: Math.round(ratio * 100) / 100,
      ok,
      reason: ok ? null
        : `razón ${ratio.toFixed(2)}:1 < ${pair.min}:1 (${pair.kind}). ${[fg, ...layers].map(describe).join('; ')}. `
          + `Qué hacer: ${fgSolid.luminance() > bg.luminance() ? 'aclara el primer plano u oscurece el fondo' : 'oscurece el primer plano o aclara el fondo'} hasta ≥ ${pair.min}:1.`,
    };
  } catch (e) {
    if (!(e instanceof TokenError)) throw e;
    return { ...base, fgHex: null, bgHex: null, ratio: null, ok: false, reason: `${e.message}. Qué hacer: ${e.hint}.` };
  }
}

// ─── Principal ───────────────────────────────────────────────────────────────

const USAGE = 'uso: node Tests/ui/contrast.mjs [--file <tokens.css>] [--json]';

function parseArgs(argv) {
  const opts = { file: DEFAULT_FILE, json: false };
  for (let i = 0; i < argv.length; i++) {
    const a = argv[i];
    if (a === '--json') opts.json = true;
    else if (a === '--file') {
      const v = argv[++i];
      if (!v || v.startsWith('--')) throw new UsageError(`--file necesita una ruta.\n${USAGE}`);
      opts.file = path.resolve(v);
    } else if (a === '--help' || a === '-h') { console.log(USAGE); process.exit(0); }
    else throw new UsageError(`opción desconocida: ${a}\n${USAGE}`);
  }
  return opts;
}

function table(rows) {
  const widths = rows[0].map((_, c) => Math.max(...rows.map(r => r[c].length)));
  return rows.map(r => '  ' + r.map((cell, c) => cell.padEnd(widths[c])).join('  ').trimEnd()).join('\n');
}

function main() {
  const opts = parseArgs(process.argv.slice(2));
  let src;
  try {
    src = fs.readFileSync(opts.file, 'utf8');
  } catch (e) {
    throw new UsageError(`no se pudo leer ${opts.file}: ${e.message}`);
  }
  const shown = path.relative(process.cwd(), opts.file) || opts.file;
  const { light, dark } = themes(parseRules(src));
  if (!light.blocks.length)
    throw new UsageError(`${shown} no tiene bloques :root ni :root, [data-bs-theme="light"]: no hay tema claro que medir.`);
  const notes = [];
  if (!dark.darkBlocks.length) notes.push(`aviso: ${shown} no tiene bloque [data-bs-theme="dark"]; el tema oscuro usa los mismos tokens que el claro.`);

  const report = [light, dark].map(theme => ({
    theme: theme.label,
    blocks: (theme.darkBlocks ?? theme.blocks).map(b => `${b.selector} (línea ${b.line})`),
    tokens: theme.tokens.size,
    results: PAIRS.map(p => measure(theme, opts.file, p)),
  }));
  const failures = report.flatMap(t => t.results.filter(r => !r.ok).map(r => ({ theme: t.theme, ...r })));

  if (opts.json) {
    console.log(JSON.stringify({ file: opts.file, notes, themes: report, failures: failures.length }, null, 2));
    return failures.length ? 1 : 0;
  }

  console.log(`contraste WCAG 2.x de ${shown}`);
  for (const n of notes) console.log(n);
  for (const t of report) {
    const from = t.theme === 'oscuro' ? `tema claro + ${t.blocks.join(', ') || '(sin bloque oscuro)'}` : t.blocks.join(', ');
    console.log(`\ntema ${t.theme}: ${t.tokens} tokens (${from})`);
    const rows = [['par', 'primer plano', 'fondo', 'razón', 'mín.', '']];
    for (const r of t.results)
      rows.push([`${r.fg} / ${r.bg}`, r.fgHex ?? '—', r.bgHex ?? '—', r.ratio === null ? '—' : `${r.ratio.toFixed(2)}${r.clipped ? '*' : ''}`, `${r.min}`, r.ok ? 'OK' : 'FALLA']);
    console.log(table(rows));
  }
  if (report.some(t => t.results.some(r => r.clipped))) console.log('\n  * algún color del par cae fuera de la gama sRGB y se recortó antes de medir.');

  if (failures.length) {
    console.log(`\nFALLA: ${failures.length} par(es) no cumplen:`);
    for (const f of failures) console.log(`  tema ${f.theme} · ${f.fg} sobre ${f.bg}: ${f.reason}`);
  }
  console.log(failures.length ? '\nresultado: FALLA' : '\nresultado: OK (todos los pares cumplen)');
  return failures.length ? 1 : 0;
}

try {
  process.exitCode = main();
} catch (e) {
  if (e instanceof UsageError) {
    console.error(`contrast: ${e.message}`);
  } else {
    console.error(`contrast: error inesperado: ${e.message}`);
    console.error(e.stack);
  }
  process.exitCode = 2;
}
