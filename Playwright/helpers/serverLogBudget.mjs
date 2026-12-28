// UI2-C · the server's error budget. Every `warn:`, `fail:` or `crit:` entry Kmila.Web wrote while the
// functional suite ran (the instance's kmila-web.log) fails the run, unless the list below expects it and says
// why. It prints each unexpected entry with its level, category, event id, line in the log and message, and
// how many entries each expected reason covered; the same goes to test-results/func/server-log-budget.txt
// (rule 25: a failure says what was logged and where).
//   node helpers/serverLogBudget.mjs <kmila-web.log>
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

/**
 * Entries the suite expects: the logger category (exact), a pattern of the message, and why it is not a fault.
 * A test that provokes a warning on purpose names itself here.
 */
const EXPECTED = [
  {
    category: 'Microsoft.AspNetCore.HttpsPolicy.HttpsRedirectionMiddleware',
    message: /Failed to determine the https port for redirect/,
    why: 'the test instance listens on HTTP only (--urls http://127.0.0.1:5301): there is no HTTPS port to redirect to',
  },
  {
    category: 'Microsoft.AspNetCore.DataProtection.KeyManagement.XmlKeyManager',
    message: /No XML encryptor configured/,
    why: 'a fresh HOME has no Data Protection key ring: its first key is created and kept unencrypted in the test HOME',
  },
  {
    category: 'Kmila.Shared.Services.Workbench.WorkbenchState',
    message: /The saved workbench arrangement \(kmila-workbench\) was not used/,
    why: 'c06-mesa «a broken saved arrangement…» saves invalid JSON on purpose and checks that it is reported',
  },
  {
    category: 'Kmila.Shared.Repositories.ProjectFiles',
    message: /\/f1_conflict_[^/]+\/ha\.vhdl' changed outside Kmila since it was last saved; nothing was written/,
    why: 'c12-cambios-externos «a conflict is not saved over the disk» changes the file outside Kmila on purpose and checks that the save stops',
  },
  // Both entries come from one event: a test's page closes while BlazorBootstrap disposes a Modal, whose
  // DisposeAsyncCore calls JS after the circuit is gone (TaskCanceledException inside the library). The App does
  // not reach that code; seen once in four c08 runs (UI2-D, handoff «Pendientes»).
  {
    category: 'Microsoft.AspNetCore.Components.Server.Circuits.RemoteRenderer',
    message: /A task was canceled\.[\s\S]*BlazorBootstrap\.Modal\.DisposeAsyncCore/,
    why: 'BlazorBootstrap Modal disposed after the page closed (library code, not the App)',
  },
  {
    category: 'Microsoft.AspNetCore.Components.Server.Circuits.CircuitHost',
    message: /A task was canceled\.[\s\S]*BlazorBootstrap\.Modal\.DisposeAsyncCore/,
    why: 'the same disposal, reported by the circuit that was closing',
  },
];

const file = process.argv[2];
if (!file) {
  console.error('[func] serverLogBudget: no log given. Usage: node helpers/serverLogBudget.mjs <kmila-web.log>');
  process.exit(2);
}
if (!fs.existsSync(file)) {
  console.error(`[func] serverLogBudget: the instance's log ${file} does not exist; did the suite's globalSetup start Kmila.Web?`);
  process.exit(2);
}

// The console logger writes `level: Category[EventId]` and then the message indented by six spaces.
const head = /^(warn|fail|crit): (.+?)\[(\d+)\]\s*$/;
const lines = fs.readFileSync(file, 'utf8').split('\n');
const entries = [];
for (let i = 0; i < lines.length; i++) {
  const m = head.exec(lines[i]);
  if (!m) continue;
  const body = [];
  for (let j = i + 1; j < lines.length && /^\s/.test(lines[j]); j++) body.push(lines[j].trim());
  entries.push({ level: m[1], category: m[2], event: m[3], line: i + 1, message: body.join('\n') });
}

const covered = new Map(EXPECTED.map((e) => [e, 0]));
const unexpected = [];
for (const e of entries) {
  const rule = EXPECTED.find((x) => x.category === e.category && x.message.test(e.message));
  if (rule) covered.set(rule, covered.get(rule) + 1);
  else unexpected.push(e);
}

const out = [];
out.push(`[func] server log budget: ${entries.length} warn/fail/crit entries in ${file}; ${unexpected.length} unexpected`);
for (const [rule, n] of covered) if (n > 0) out.push(`  expected ×${n}: ${rule.category} — ${rule.why}`);
for (const e of unexpected) {
  const msg = e.message.split('\n');
  out.push(`  UNEXPECTED ${e.level} at ${file}:${e.line}: ${e.category}[${e.event}]`);
  out.push(...msg.slice(0, 6).map((l) => `      ${l}`));
  if (msg.length > 6) out.push(`      … ${msg.length - 6} more lines in the log`);
}
if (unexpected.length) out.push('  Fix the App, or, when the entry is what a test provokes on purpose, add it to EXPECTED in helpers/serverLogBudget.mjs with its reason.');

const text = out.join('\n');
console.log(text);
const here = path.dirname(fileURLToPath(import.meta.url));
const report = path.resolve(here, '..', 'test-results', `func${process.env.KMILA_FUNC_SUFFIX ?? ''}`, 'server-log-budget.txt');
fs.mkdirSync(path.dirname(report), { recursive: true });
fs.writeFileSync(report, text + '\n');
process.exit(unexpected.length ? 1 : 0);
