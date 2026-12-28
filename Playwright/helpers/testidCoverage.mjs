// UI2-C · which of the App's test ids the functional suite exercises.
// Lists every `data-testid="…"`, `TestId="…"` and `TestId: "…"` in App/Kmila/Kmila.Shared (razor and C#)
// and looks for each in the string literals of tests/20-func and of the page objects and fixtures they
// use. An id with a dynamic part (`project-row-@p.Id`, `{TestId}-play`) counts as a prefix: it is
// covered when a literal starts with that prefix. It prints the count and every id not covered with its
// file:line, and writes the same to test-results/func/testid-coverage.txt. It never fails the run: the
// number is evidence for FUNCIONAL.md, not a gate.
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const pw = path.resolve(here, '..');
const shared = path.resolve(pw, '../../App/Kmila/Kmila.Shared');

function walk(dir, exts, out = []) {
  for (const e of fs.readdirSync(dir, { withFileTypes: true })) {
    if (e.name === 'bin' || e.name === 'obj' || e.name === 'node_modules' || e.name === 'wwwroot') continue;
    const p = path.join(dir, e.name);
    if (e.isDirectory()) walk(p, exts, out);
    else if (exts.some((x) => e.name.endsWith(x))) out.push(p);
  }
  return out;
}

// 1. The App's ids.
const ids = new Map(); // id or prefix* → first file:line
const idRe = /(?:data-testid|TestId)\s*[=:]\s*"([^"]+)"/g;
for (const file of walk(shared, ['.razor', '.cs'])) {
  const lines = fs.readFileSync(file, 'utf8').split('\n');
  lines.forEach((line, i) => {
    for (const m of line.matchAll(idRe)) {
      let id = m[1];
      // A dynamic part makes it a prefix: everything up to the first @, { or (.
      const cut = id.search(/[@{(]/);
      if (cut === 0) continue; // fully dynamic (`@TestId`, `@(TestId)-play`): its parts are listed where it is used
      if (cut > 0) id = id.slice(0, cut) + '*';
      if (!ids.has(id)) ids.set(id, `${path.relative(shared, file)}:${i + 1}`);
    }
  });
}

// 2. What the functional suite names.
const sources = [
  ...walk(path.join(pw, 'tests/20-func'), ['.ts']),
  ...walk(path.join(pw, 'pageobjects'), ['.ts']),
  ...walk(path.join(pw, 'fixtures'), ['.ts']),
];
const literals = new Set();
for (const file of sources) {
  const text = fs.readFileSync(file, 'utf8');
  for (const m of text.matchAll(/['"`]([a-z0-9][a-z0-9-]*[a-z0-9-])['"`$]/gi)) literals.add(m[1]);
  // `${…}` templates: their static head, e.g. `project-menu-${id}` → project-menu-
  for (const m of text.matchAll(/`([a-z0-9-]+)\$\{/gi)) literals.add(m[1]);
}

const covered = [], missing = [];
for (const [id, where] of ids) {
  const isPrefix = id.endsWith('*');
  const head = isPrefix ? id.slice(0, -1) : id;
  const hit = isPrefix ? [...literals].some((l) => l.startsWith(head)) : literals.has(id) || [...literals].some((l) => l.endsWith('-') && id.startsWith(l));
  (hit ? covered : missing).push(`${id}  (${where})`);
}
missing.sort();
const report = [
  `test ids in Kmila.Shared: ${ids.size}; named by tests/20-func (with its page objects and fixtures): ${covered.length} (${(100 * covered.length / Math.max(1, ids.size)).toFixed(1)} %)`,
  `not covered (${missing.length}):`,
  ...missing.map((m) => `  ${m}`),
].join('\n');
console.log(report.split('\n').slice(0, 2).join('\n'));
const outDir = path.join(pw, `test-results/func${process.env.KMILA_FUNC_SUFFIX ?? ''}`);
fs.mkdirSync(outDir, { recursive: true });
fs.writeFileSync(path.join(outDir, 'testid-coverage.txt'), report + '\n');
console.log(`[func] full list: ${path.relative(process.cwd(), path.join(outDir, 'testid-coverage.txt'))}`);
