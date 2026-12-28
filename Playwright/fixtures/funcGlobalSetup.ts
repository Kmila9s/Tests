import * as path from 'path';
import { newHome, startServer, writeState, FUNC_URL } from './funcServer';

/** UI2-C: a fresh Kmila.Web with an empty HOME for this run of the functional suite. */
export default async function globalSetup() {
  const home = newHome();
  const log = path.join(home, 'kmila-web.log');
  writeState({ home, log, startedAt: new Date().toISOString() });
  await startServer(home, log);
  console.log(`[func] Kmila.Web on ${FUNC_URL}, HOME ${home}`);
}
