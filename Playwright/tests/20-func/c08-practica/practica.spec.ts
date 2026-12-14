import * as fs from 'fs';
import * as path from 'path';
import { Page } from '@playwright/test';
import { test, expect, downloadOf, wait } from '../../../fixtures/func';
import { Monaco } from '../../../pageobjects/Monaco';

/**
 * UI2-C8 · Práctica: the catalog (filters, search, progress) and an exercise of each kind graded with its
 * reference solution (the one PracticeValidator uses), the hints (locked, earned, forced), the history, the GHDL
 * notices (rule 26), reset and the session export (Markdown and ZIP).
 * Exercises: App/Kmila/Kmila.Shared/wwwroot/Practice/manifest.json and their folders.
 */
test.describe.configure({ mode: 'serial' });

const PRACTICE = path.join(__dirname, '../../../../../App/Kmila/Kmila.Shared/wwwroot/Practice');
const file = (folder: string, name: string) => fs.readFileSync(path.join(PRACTICE, folder, name), 'utf8');
const AND_GATE = 'm1-from-zero/easy/02-and-gate';
const OR_GATE = 'm1-from-zero/easy/03-or-gate';

/** What the editor starts with: the starter, or (an empty one, «from zero») a comment that names the exercise. */
async function expectStarter(monaco: Monaco, id: string, folder: string) {
  const starter = file(folder, 'starter.vhdl');
  if (starter.trim().length > 0) expect(await monaco.getValue(), `${id}: the editor starts with the starter`).toBe(starter);
  else expect(await monaco.getValue(), `${id}: an empty starter becomes a comment naming the exercise`).toMatch(/^-- .*AND gate/);
}

async function openExercise(page: Page, id: string): Promise<Monaco> {
  await page.goto(`/practice/${id}`);
  await expect(page.getByTestId('practice-view'), `/practice/${id} should open the exercise`).toBeVisible({ timeout: wait(20_000) });
  const monaco = new Monaco(page);
  await monaco.waitForReady();
  return monaco;
}

/** Submits and returns the verdict's kind (Solved, WrongAnswer, BuildError, …). */
async function submit(page: Page): Promise<string> {
  // The previous verdict stays on show until grading starts: a submission is done when the history gains it.
  const attempts = page.locator('.practice-history__item');
  const before = await attempts.count();
  await page.getByTestId('practice-submit').click();
  await expect(attempts, 'the submission should be graded and kept in the history').toHaveCount(before + 1, { timeout: wait(60_000) });
  const verdict = page.getByTestId('practice-verdict');
  await expect(verdict, 'a submission should give a verdict').toBeVisible({ timeout: wait(60_000) });
  await expect(page.getByTestId('practice-submit'), 'grading should finish').toBeEnabled({ timeout: wait(60_000) });
  return (await verdict.getAttribute('data-kind')) ?? '';
}

/** The solved count of the meter on /practice (it reads 0 until the progress loads: poll it). */
async function solvedNow(page: Page): Promise<number> {
  const text = await page.getByTestId('practice-progress-solved').locator('.learn-meter__count').innerText();
  const m = text.match(/(\d+)\s*\/\s*\d+/);
  expect(m, `the solved meter should read «done / total», it reads «${text}»`).not.toBeNull();
  return Number(m![1]);
}

test('the catalog filters by difficulty and kind, and the search finds an exercise', async ({ page }) => {
  await page.goto('/practice');
  const andGate = page.getByTestId('practice-card-m1-and-gate');
  await expect(andGate, 'the catalog lists the AND gate').toBeVisible({ timeout: wait(20_000) });

  await page.getByTestId('practice-difficulty-expert').click();
  await expect(andGate, '«Hard» hides an easy exercise').toBeHidden();
  await expect(page.getByTestId('practice-card-m1-traffic-fsm'), 'and keeps a hard one').toBeVisible();
  await page.getByTestId('practice-difficulty-all').click();

  await page.getByTestId('practice-modality-fixbug').click();
  await expect(page.getByTestId('practice-section-fromzero'), '«Fix the bug» hides the other kinds').toHaveCount(0);
  await expect(page.getByTestId('practice-card-m2-and-vs-or')).toBeVisible();
  await page.getByTestId('practice-modality-all').click();
  await expect(page.getByTestId('practice-section-fromzero'), '«All» shows every kind again').toBeVisible();

  const search = page.getByTestId('practice-search');
  await search.fill('and gate');
  await expect(andGate, 'searching «and gate» finds it').toBeVisible();
  await expect(page.getByTestId('practice-card-m1-traffic-fsm'), 'and leaves out the rest').toBeHidden();
  await search.fill('zzzz-no-such-exercise');
  await expect(page.getByTestId('practice-empty').first(), 'no match says so').toBeVisible();
  await page.locator('.learn-hero__search-clear').click();
  await expect(search, 'the clear button empties the search').toHaveValue('');
  await expect(andGate).toBeVisible();
});

test('each kind of exercise: the starter as given is not solved, the reference solution is', async ({ page }) => {
  const kinds = [
    ['m1-and-gate', AND_GATE, 'BuildError'],             // from zero: an empty file builds nothing
    ['m2-and-vs-or', 'm2-fix-bug/easy/03-and-vs-or', 'WrongAnswer'],
    ['m3-and-fill', 'm3-fill-gap/easy/02-and-fill', 'WrongAnswer'],
  ] as const;
  for (const [id, folder, starterVerdict] of kinds) {
    const monaco = await openExercise(page, id);
    await expectStarter(monaco, id, folder);
    expect(await submit(page), `${id}: the starter as given`).toBe(starterVerdict);
    if (starterVerdict === 'BuildError')
      await expect(page.getByTestId('practice-build-error'), `${id}: a build error says why`).not.toBeEmpty();
    else
      await expect(page.getByTestId('practice-test-result').filter({ has: page.locator('.t-detail') }).first(),
        `${id}: a failed test shows the instant, the signal and got ≠ expected`).toContainText('≠');

    await monaco.setValue(file(folder, 'solution.vhdl'));
    expect(await submit(page), `${id}: the reference solution (as PracticeValidator)`).toBe('Solved');
    const results = page.getByTestId('practice-test-result');
    await expect.poll(() => results.count(), { message: `${id}: one row per test` }).toBeGreaterThan(1);
    await expect(results.and(page.locator('[data-passed="false"]')), `${id}: every test passes`).toHaveCount(0);
    await expect(page.getByTestId('practice-reveal'), `${id}: solving reveals every test`).toBeVisible();
  }
});

test('hints: locked until two different failed tries, earned then, forced when stuck; the note says they were used', async ({ page }) => {
  const monaco = await openExercise(page, 'm1-or-gate');
  await page.getByTestId('practice-reset').click();
  await expect(page.getByTestId('practice-hint-locked'), 'with no failed try the first hint is locked').toBeVisible();

  await monaco.setValue(file(OR_GATE, 'solution.vhdl').replace('a or b', 'a and b'));
  expect(await submit(page), 'AND instead of OR').toBe('WrongAnswer');
  await expect(page.getByTestId('practice-hint-locked'), 'one failed try is not enough').toContainText('1');
  await monaco.setValue(file(OR_GATE, 'solution.vhdl').replace('a or b', 'a xor b'));
  expect(await submit(page), 'XOR instead of OR').toBe('WrongAnswer');

  await page.getByTestId('practice-hint-reveal').click();
  await expect(page.getByTestId('practice-hint').and(page.locator('[data-level="1"]')), 'two different failed tries earn hint 1').toBeVisible();
  await expect(page.getByTestId('practice-hint-used'), 'the note says a hint was used').toBeVisible();
  await page.getByTestId('practice-hint-stuck').click();
  await expect(page.getByTestId('practice-hint').and(page.locator('[data-level="2"]')), '«I\'m stuck» forces the next one').toBeVisible();
});

test('the history loads an earlier try; a form GHDL rejects is a notice, graded by behaviour; reset and export', async ({ page }) => {
  const monaco = await openExercise(page, 'm1-or-gate');
  const history = page.getByTestId('practice-history');
  await expect(history, 'the tries of this exercise are kept').toBeVisible();
  await history.locator('summary').click();
  const loads = page.getByTestId('practice-history-load');
  await expect.poll(() => loads.count(), { message: 'both tries of the hints test are listed' }).toBeGreaterThanOrEqual(2);
  const xorTry = page.locator('.practice-history__item').filter({ has: loads }).first();
  await xorTry.getByTestId('practice-history-load').click();
  await expect.poll(() => monaco.getValue(), { message: 'loading the newest try puts its code back (the XOR one)' }).toContain('a xor b');

  // Rule 26: an unknown unit is what GHDL rejects; Kmila runs the design without it and says so.
  await monaco.setValue(file(OR_GATE, 'solution.vhdl').replace('use IEEE.STD_LOGIC_1164.ALL;', 'use IEEE.STD_LOGIC_1164.ALL;\nuse ieee.NUMERSTD.all;'));
  expect(await submit(page), 'it behaves as an OR gate').toBe('Solved');
  await expect(page.getByTestId('practice-notices'), 'and the notice names what GHDL rejects').toContainText(/numerstd/i);

  const md = await downloadOf(page, async () => {
    await page.getByTestId('practice-export').click();
    await page.getByTestId('practice-export-md').check();
    await page.getByTestId('practice-export-submit').click();
  }, 'export the session as Markdown');
  expect(md.name, `the Markdown export is a .md: «${md.name}»`).toMatch(/\.md$/);
  expect(md.text, 'it names the exercise').toMatch(/OR gate/i);
  expect(md.text, 'and holds the tries').toMatch(/xor/);
  const zip = await downloadOf(page, async () => {
    await page.getByTestId('practice-export').click();
    await page.getByTestId('practice-export-zip').check();
    await page.getByTestId('practice-export-submit').click();
  }, 'export the session as ZIP');
  expect(zip.name, `the ZIP export is a .zip: «${zip.name}»`).toMatch(/\.zip$/);
  expect(zip.bytes.subarray(0, 2).toString('latin1'), 'a ZIP starts with «PK»').toBe('PK');

  await page.getByTestId('practice-reset').click();
  await expect.poll(() => monaco.getValue(), { message: '«Reset» puts the starter back' }).toMatch(/^-- .*OR gate/);
  await expect(page.getByTestId('practice-verdict'), 'and clears the verdict').toHaveCount(0);
});

test('progress survives a reload: solved exercises count and their cards say so', async ({ page }) => {
  await page.goto('/practice');
  await expect.poll(() => solvedNow(page), { message: 'the four exercises solved in this file count' }).toBeGreaterThanOrEqual(4);
  const solved = await solvedNow(page);
  await page.reload();
  await expect.poll(() => solvedNow(page), { message: 'the same after a reload' }).toBe(solved);
  for (const id of ['m1-and-gate', 'm2-and-vs-or', 'm3-and-fill', 'm1-or-gate'])
    await expect(page.locator('.learn-card', { has: page.getByTestId(`practice-card-${id}`) }), `${id} is marked solved`).toHaveClass(/is-done/);
  await expect(page.locator('.learn-card', { has: page.getByTestId('practice-card-m1-nand-gate') }), 'one never tried is not').not.toHaveClass(/is-done/);
});
