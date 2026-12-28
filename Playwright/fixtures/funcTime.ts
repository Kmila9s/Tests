/**
 * UI2-D · how long the functional suite waits. Its waits were measured on the development Mac; a slower
 * machine (the homelab CI, a Raspberry Pi class board, 3–5× slower) sets KMILA_FUNC_TIME_FACTOR so every
 * wait grows by the same factor. Only how long a test waits changes, never what it asserts
 * (user decision 2026-12-13). Unset means 1: the Mac waits exactly as before.
 */
export const TIME_FACTOR = (() => {
  const raw = process.env.KMILA_FUNC_TIME_FACTOR;
  if (raw === undefined || raw === '') return 1;
  const factor = Number(raw);
  if (!Number.isFinite(factor) || factor < 1)
    throw new Error(`UI2-D: KMILA_FUNC_TIME_FACTOR must be a number ≥ 1 (it was «${raw}»): it multiplies the functional ` +
      `suite's waits on a slower machine (the homelab CI sets 4); leave it unset on the Mac.`);
  return factor;
})();

/** `ms` (a wait measured on the Mac) scaled by TIME_FACTOR. */
export function wait(ms: number): number {
  return Math.round(ms * TIME_FACTOR);
}

/** A wait as people read it, for messages: «90 s» or «90 s × 4 = 360 s». */
export function waitText(ms: number): string {
  const s = (n: number) => `${Math.round(n / 1000)} s`;
  return TIME_FACTOR === 1 ? s(ms) : `${s(ms)} × ${TIME_FACTOR} = ${s(wait(ms))}`;
}
