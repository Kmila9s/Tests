import { readState, stopServer, FUNC_URL } from './funcServer';

/**
 * UI2-C: stops this run's instance (only its port). The HOME stays: `run-func.sh` deletes it when the
 * run passed and KEEP_FUNC_HOME is not set, so a failed run keeps its data and log to look at.
 */
export default async function globalTeardown() {
  stopServer();
  const { home } = readState();
  console.log(`[func] stopped ${FUNC_URL}; HOME kept at ${home}`);
}
