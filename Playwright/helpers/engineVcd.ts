import * as fs from 'fs';
import * as path from 'path';
import { execFileSync } from 'child_process';

/**
 * UI2-C10 (I1): what the engine simulates, by the CLI (`kmila sim`), to compare with the VCD the App's waveform
 * viewer exports for the same files. The CLI must be built in Release:
 *   cd App/Kmila && dotnet build Kmila.CLI -c Release -f net10.0
 */
const CLI = path.resolve(__dirname, '../../../App/Kmila/Kmila.CLI/bin/Release/net10.0/kmila');

/** One signal's changes: [instant in fs, value as the VCD writes it] in order. */
export type Changes = Array<[bigint, string]>;

const FS_PER: Record<string, bigint> = { fs: 1n, ps: 1_000n, ns: 1_000_000n, us: 1_000_000_000n, ms: 1_000_000_000_000n, s: 1_000_000_000_000_000n };

/**
 * Reads a VCD into each signal's changes, by its leaf name (the part after the last dot or scope). A name met twice
 * (a testbench signal and the port it drives) keeps its first variable: both carry the same value.
 */
export function readVcd(text: string, what: string): Map<string, Changes> {
  const ts = text.match(/\$timescale\s+(\d+)\s*(fs|ps|ns|us|ms|s)\s+\$end/);
  if (!ts) throw new Error(`${what}: no $timescale in the VCD (first 200 characters: ${JSON.stringify(text.slice(0, 200))})`);
  const unit = BigInt(ts[1]) * FS_PER[ts[2]];
  const byId = new Map<string, string>();
  const out = new Map<string, Changes>();
  for (const m of text.matchAll(/\$var\s+\S+\s+\d+\s+(\S+)\s+(\S+)(?:\s+\[[^\]]*\])?\s+\$end/g)) {
    const leaf = m[2].split(/[.\/]/).pop()!;
    if (out.has(leaf)) continue;
    byId.set(m[1], leaf);
    out.set(leaf, []);
  }
  const body = text.slice(text.indexOf('$enddefinitions'));
  let t = 0n;
  for (const raw of body.split(/\r?\n/)) {
    const line = raw.trim();
    if (!line || line.startsWith('$')) continue;
    if (line.startsWith('#')) { t = BigInt(line.slice(1)) * unit; continue; }
    let value: string, id: string;
    if (/^[bBrR]/.test(line)) { const [v, i] = line.slice(1).split(/\s+/); value = v; id = i; }
    else { value = line[0]; id = line.slice(1); }
    const leaf = byId.get(id);
    if (!leaf) continue;
    const list = out.get(leaf)!;
    if (list.length > 0 && list[list.length - 1][0] === t) list[list.length - 1] = [t, value];
    else if (list.length === 0 || list[list.length - 1][1] !== value) list.push([t, value]);
  }
  return out;
}

/** Runs `kmila sim` on `top` (with `files`) and returns its VCD. */
export function engineVcd(dir: string, top: string, files: string[], duration: string): string {
  if (!fs.existsSync(CLI))
    throw new Error(`the CLI is not built at ${CLI}: cd App/Kmila && dotnet build Kmila.CLI -c Release -f net10.0`);
  const args = ['sim', '--top-file', path.join(dir, top), ...files.flatMap((f) => ['--file', path.join(dir, f)]),
    '--duration', duration, '--output-format', 'vcd', '--quiet'];
  try {
    return execFileSync(CLI, args, { encoding: 'utf8', timeout: 120_000, stdio: ['ignore', 'pipe', 'pipe'] });
  } catch (e: any) {
    throw new Error(`kmila ${args.join(' ')} failed (exit ${e.status}): ${e.stderr || e.message}`, { cause: e });
  }
}

/** A value without leading zeros of a vector («0011» and «11» are the same change). */
const norm = (v: string) => (v.length > 1 && /^[01]+$/.test(v) ? v.replace(/^0+(?=.)/, '') : v.toLowerCase());

/**
 * Each difference between the App's and the engine's changes, for the App's signals, up to `untilFs`: the signal,
 * the instant and both values (rule 25: never only «N differences»).
 */
export function vcdDifferences(app: Map<string, Changes>, engine: Map<string, Changes>, untilFs: bigint): string[] {
  const diffs: string[] = [];
  for (const [name, appChanges] of app) {
    const eng = engine.get(name);
    if (!eng) { diffs.push(`«${name}»: in the App's VCD, not in the engine's (engine has: ${[...engine.keys()].join(', ')})`); continue; }
    const a = appChanges.filter(([t]) => t <= untilFs);
    const e = eng.filter(([t]) => t <= untilFs);
    const n = Math.max(a.length, e.length);
    for (let i = 0; i < n; i++) {
      const [ta, va] = a[i] ?? [undefined, undefined];
      const [te, ve] = e[i] ?? [undefined, undefined];
      if (ta !== te || norm(va ?? '') !== norm(ve ?? '')) {
        diffs.push(`«${name}» change #${i + 1}: App ${ta === undefined ? '(none)' : `${ta} fs = ${va}`}, engine ${te === undefined ? '(none)' : `${te} fs = ${ve}`}`);
        break;
      }
    }
  }
  return diffs;
}
