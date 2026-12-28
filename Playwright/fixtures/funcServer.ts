import { spawn, execFileSync } from 'child_process';
import * as fs from 'fs';
import * as os from 'os';
import * as path from 'path';
import { wait } from './funcTime';

/**
 * UI2-C · the functional suite's own Kmila.Web: a fresh instance per run, on its own port and with an
 * empty HOME, so every run starts from first use and no run inherits another's projects or settings.
 * Its data folder is named by `KMILA_DATA_DIR` (AppDataRoot, P13 of the UI queue): on macOS a temporary
 * `HOME` alone does not move `~/Library/Application Support/KmilaData`. `HOME` and `CFFIXED_USER_HOME`
 * still point at the temporary folder for everything else; the start fails if a database appears there.
 *
 * Stopping matches only this port (`pkill -f "urls http://127.0.0.1:<port>"`), never `Kmila.Web`:
 * other sessions run their own instances (handoff rule 6).
 */
export const FUNC_PORT = Number(process.env.KMILA_FUNC_PORT ?? 5301);
export const FUNC_URL = `http://127.0.0.1:${FUNC_PORT}`;
/** What tells the files of a run on another port apart (`-5302`), so two parts of the suite can run at once; empty on :5301. */
export const FUNC_SUFFIX = FUNC_PORT === 5301 ? '' : `-${FUNC_PORT}`;

const ROOT = path.resolve(__dirname, '../../..');
const WEB_PROJECT = path.join(ROOT, 'App/Kmila/Kmila.Web');
const STATE_FILE = path.join(__dirname, '..', `.func-state${FUNC_SUFFIX}.json`);

export interface FuncState {
  home: string;
  log: string;
  startedAt: string;
}

/**
 * The instance's data folder (database, projects, user assets), named by KMILA_DATA_DIR (AppDataRoot, P13 of the
 * UI queue): on macOS a temporary HOME alone does not move it, so the variable is what keeps the user's data apart.
 */
export function dataRoot(home: string): string {
  return path.join(home, 'KmilaData');
}

/** Where the instance would write if it ignored KMILA_DATA_DIR and followed HOME (it must stay empty). */
function homeDataRoot(home: string): string {
  return path.join(home, 'Library', 'Application Support', 'KmilaData');
}

export function readState(): FuncState {
  if (!fs.existsSync(STATE_FILE))
    throw new Error(`UI2-C: no state file ${STATE_FILE}: the functional suite's globalSetup did not run (use playwright.func.config.ts or run-func.sh)`);
  return JSON.parse(fs.readFileSync(STATE_FILE, 'utf8')) as FuncState;
}

export function writeState(state: FuncState) {
  fs.writeFileSync(STATE_FILE, JSON.stringify(state, null, 2));
}

/** Stops the instance on FUNC_PORT, if any (only that port's processes). */
export function stopServer() {
  try {
    execFileSync('pkill', ['-f', `urls ${FUNC_URL}`]);
  } catch (e) {
    // pkill exits 1 when nothing matched: there was no instance to stop. Anything else is reported.
    const status = (e as { status?: number }).status;
    if (status !== 1) throw new Error(`UI2-C: pkill -f "urls ${FUNC_URL}" failed with status ${status}`, { cause: e });
  }
}

async function isUp(): Promise<boolean> {
  try {
    const r = await fetch(FUNC_URL + '/', { redirect: 'manual' });
    return r.status === 200;
  } catch {
    // Connection refused while the server starts: not up yet (the caller polls until its deadline).
    return false;
  }
}

async function waitDown(timeoutMs = wait(20_000)) {
  const end = Date.now() + timeoutMs;
  while (Date.now() < end) {
    if (!(await isUp())) return;
    await new Promise((r) => setTimeout(r, 250));
  }
  throw new Error(`UI2-C: the instance on ${FUNC_URL} did not stop within ${timeoutMs} ms after pkill`);
}

/**
 * Starts Kmila.Web (Release, already built: `--no-build`) on FUNC_PORT with `home` as its HOME and waits
 * until it answers 200 and has created its database in that HOME. Fails with the reason and the tail of
 * its log otherwise (rule 25).
 */
export async function startServer(home: string, log: string, timeoutMs = wait(120_000)) {
  stopServer();
  await waitDown();
  fs.mkdirSync(path.join(home, 'Library', 'Application Support'), { recursive: true });
  const out = fs.openSync(log, 'a');
  const child = spawn('dotnet', [
    'run', '--project', WEB_PROJECT, '-c', 'Release', '-f', 'net10.0', '--no-build', '--no-launch-profile',
    '--urls', FUNC_URL,
  ], {
    cwd: path.join(ROOT, 'App/Kmila'),
    env: { ...process.env, HOME: home, CFFIXED_USER_HOME: home, KMILA_DATA_DIR: dataRoot(home), ASPNETCORE_ENVIRONMENT: 'Development' },
    detached: true,
    stdio: ['ignore', out, out],
  });
  child.unref();

  const end = Date.now() + timeoutMs;
  const db = path.join(dataRoot(home), 'kmila.db');
  while (Date.now() < end) {
    if (child.exitCode !== null) break;
    if ((await isUp()) && fs.existsSync(db)) {
      const stray = path.join(homeDataRoot(home), 'kmila.db');
      if (fs.existsSync(stray)) {
        stopServer();
        throw new Error(`UI2-C: Kmila.Web on ${FUNC_URL} also created ${stray}: it does not keep to KMILA_DATA_DIR ` +
          `(${dataRoot(home)}), so it may write to the user's real data. See AppDataRoot.Resolve (P13).`);
      }
      return;
    }
    await new Promise((r) => setTimeout(r, 500));
  }
  const tail = fs.existsSync(log) ? fs.readFileSync(log, 'utf8').split('\n').slice(-25).join('\n') : '(no log)';
  const why = child.exitCode !== null ? `the process exited with code ${child.exitCode}`
    : !(await isUp()) ? `it did not answer 200 within ${timeoutMs} ms`
    : `it answers but created no database at ${db} (is KMILA_DATA_DIR honoured? see AppDataRoot.Resolve)`;
  stopServer();
  throw new Error(`UI2-C: Kmila.Web on ${FUNC_URL} with HOME ${home} did not start: ${why}. ` +
    `Build it first (dotnet build Kmila.Web -c Release -f net10.0 in App/Kmila). Last lines of ${log}:\n${tail}`);
}

/** Restarts the instance on the same HOME (the persistence tests: what survives a server restart). */
export async function restartServer() {
  const s = readState();
  stopServer();
  await waitDown();
  await startServer(s.home, s.log);
}

/** A new empty HOME under the system temp folder. */
export function newHome(): string {
  const stamp = new Date().toISOString().replace(/[:.]/g, '-');
  return fs.mkdtempSync(path.join(os.tmpdir(), `kmila-pw-func-${stamp}-`));
}
