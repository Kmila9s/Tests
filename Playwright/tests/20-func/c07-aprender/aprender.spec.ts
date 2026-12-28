import { Page } from '@playwright/test';
import { test, expect, wait } from '../../../fixtures/func';

/**
 * UI2-C7 · Aprender: the map and the subjects, the search, a lesson (reading mode, done, previous and next, the
 * index, «continue»), «Try it» (run, its error, restore, open in the editor), a concept (player and quiz) and a
 * block exercise (hints and stars). The instance's language is English (the suite's default).
 * Lessons: wwwroot/Learn/manifest.json; concepts and exercises: wwwroot/Concepts/manifest.json and exercises/.
 */
test.describe.configure({ mode: 'serial' });

/** «done / total» of a progress meter on /learn. */
async function meter(page: Page, id: 'lessons' | 'concepts'): Promise<{ done: number; total: number }> {
  const text = await page.getByTestId(`learn-progress-${id}`).locator('.learn-meter__count').innerText();
  const m = text.match(/(\d+)\s*\/\s*(\d+)/);
  expect(m, `the ${id} meter should read «done / total», it reads «${text}»`).not.toBeNull();
  return { done: Number(m![1]), total: Number(m![2]) };
}

async function openLearn(page: Page) {
  await page.goto('/learn');
  await expect(page.getByTestId('learn-map'), '/learn should open on the map of steps').toBeVisible({ timeout: wait(20_000) });
}

test('the map puts each module after what it needs; subjects group the same cards; the search finds lessons', async ({ page }) => {
  await openLearn(page);
  await expect(page.getByTestId('learn-step-1').getByTestId('learn-card-digital-fundamentals'),
    'digital-fundamentals needs nothing: step 1').toBeVisible();
  await expect(page.getByTestId('learn-step-2').getByTestId('learn-card-vhdl-basics'),
    'vhdl-basics requires digital-fundamentals: step 2').toBeVisible();

  await page.getByTestId('learn-view-asignatura').click();
  await expect(page.getByTestId('learn-map'), 'by subject there is no map').toBeHidden();
  const groups = page.locator('[data-testid^="learn-group-"]');
  await expect.poll(() => groups.count(), { message: 'by subject the modules are grouped' }).toBeGreaterThan(0);
  await expect(groups.getByTestId('learn-card-digital-fundamentals'), 'the same card is in a subject').toBeVisible();
  await page.getByTestId('learn-view-route').click();
  await expect(page.getByTestId('learn-map'), 'back to the map').toBeVisible();

  const search = page.getByTestId('learn-search');
  await search.fill('boolean');
  await expect(page.getByTestId('learn-hit-digital-fundamentals-02-boolean-algebra'),
    'searching «boolean» should list the Boolean algebra lesson first').toBeVisible();
  await search.fill('zzzz-no-such-lesson');
  await expect(page.getByTestId('learn-no-match'), 'a search with no result says so').toBeVisible();
  await expect(page.getByTestId('learn-no-match'), 'and repeats what was searched').toContainText('zzzz-no-such-lesson');
  await page.locator('.learn-hero__search-clear').click();
  await expect(search, 'the clear button empties the search').toHaveValue('');
  await expect(page.getByTestId('learn-map'), 'and the map is back').toBeVisible();
});

test('a lesson: previous and next, reading mode, done (counted on /learn), the index and «continue»', async ({ page }) => {
  await openLearn(page);
  const before = await meter(page, 'lessons');

  await page.goto('/learn/digital-fundamentals/02-boolean-algebra');
  await expect(page.getByTestId('lesson-body'), 'the lesson should show its text').toBeVisible({ timeout: wait(20_000) });
  await expect(page.getByTestId('lesson-prev'), 'previous is lesson 01').toHaveAttribute('href', '/learn/digital-fundamentals/01-number-systems');
  await page.getByTestId('lesson-next').click();
  await expect(page, 'next goes to lesson 03').toHaveURL(/\/learn\/digital-fundamentals\/03-logic-gates$/);
  await expect(page.getByTestId('lesson-body')).toBeVisible();

  const reading = page.getByTestId('lesson-reading');
  const html = page.locator('html');
  const was = await html.getAttribute('data-reading');
  await reading.click();
  await expect(html, 'the reading switch centres the text (data-reading on <html>)').toHaveAttribute('data-reading', was === 'on' ? 'off' : 'on');
  await reading.click();
  await expect(html, 'and switches back').toHaveAttribute('data-reading', was ?? 'off');

  const done = page.getByTestId('lesson-complete');
  await expect(done, 'a lesson starts not done').toHaveAttribute('aria-pressed', 'false');
  await done.click();
  await expect(done, '«Mark as done» marks it').toHaveAttribute('aria-pressed', 'true');

  await page.getByTestId('lesson-index-trigger').first().click();
  const index = page.getByTestId('lesson-index');
  await expect(index, 'the index opens').toBeVisible();
  await expect(index.locator('a[href="/learn/digital-fundamentals/03-logic-gates"]'), 'with the current module open').toBeVisible();
  // Other modules are folded: the index's search finds a lesson in any of them.
  await index.getByRole('searchbox').or(index.locator('input[type="search"]')).first().fill('anatomy');
  await index.locator('a[href="/learn/vhdl-basics/01-anatomy"]').click();
  await expect(page, 'a lesson of the index opens').toHaveURL(/\/learn\/vhdl-basics\/01-anatomy$/);

  await openLearn(page);
  const after = await meter(page, 'lessons');
  expect(after, `the lessons meter should count the lesson done (before ${JSON.stringify(before)})`).toEqual({ done: before.done + 1, total: before.total });
  await expect(page.getByTestId('learn-continue'), '«continue» leads to the last lesson opened')
    .toHaveAttribute('href', '/learn/vhdl-basics/01-anatomy');

  // Put the progress back for the next tests.
  await page.goto('/learn/digital-fundamentals/03-logic-gates');
  await page.getByTestId('lesson-complete').click();
  await expect(page.getByTestId('lesson-complete'), 'done again toggles it back').toHaveAttribute('aria-pressed', 'false');
});

/** The «Try it» editor's code (the lesson page has only that Monaco editor). */
async function tryCode(page: Page, value?: string): Promise<string> {
  return page.evaluate((v) => {
    const monaco = (window as any).monaco;
    const host = document.querySelector('[data-testid="lesson-try"]');
    const ed = (monaco?.editor?.getEditors?.() ?? []).find((e: any) => host?.contains(e.getContainerDomNode()));
    if (!ed) throw new Error('no Monaco editor inside [data-testid="lesson-try"]');
    if (v !== undefined) ed.setValue(v);
    return ed.getValue() as string;
  }, value);
}

test('«Try it»: the sample runs, a broken change says why, restore puts it back, and it opens in the editor', async ({ page }) => {
  await page.goto('/learn/combinational/02-decoder');
  const panel = page.getByTestId('lesson-try');
  await expect(panel, 'at 1440 px «Try it» is a column beside the text').toBeVisible({ timeout: wait(20_000) });
  await expect.poll(() => tryCode(page).catch(() => ''), { message: 'the sample should load in «Try it»', timeout: wait(15_000) }).toMatch(/entity/i);
  const original = await tryCode(page);

  await page.getByTestId('lesson-try-run').click();
  await expect(page.getByTestId('lesson-try-waves'), 'running the sample shows its waves').toBeVisible({ timeout: wait(30_000) });

  // An architecture of an entity that does not exist does not load (a broken statement would still run: rule 26).
  await tryCode(page, original.replace('architecture rtl of decoder38', 'architecture rtl of decoder99'));
  await expect(page.getByTestId('lesson-try-restore'), 'a change offers «Restore»').toBeVisible();
  await page.getByTestId('lesson-try-run').click();
  const error = page.getByTestId('lesson-try-error');
  await expect(error, 'a design that does not build says so').toBeVisible({ timeout: wait(30_000) });
  const text = (await error.innerText()).replace(/\s+/g, ' ');
  expect(text, `the error should name what is missing: «${text}»`).toMatch(/decoder99/);
  expect(text, `and where (line 11): «${text}»`).toMatch(/\b11:\d+|line 11\b/i);
  await expect(page.getByTestId('lesson-try-waves'), 'no waves of a design that did not build').toHaveCount(0);

  await page.getByTestId('lesson-try-restore').click();
  await expect.poll(() => tryCode(page), { message: '«Restore» puts the sample back' }).toBe(original);
  await expect(page.getByTestId('lesson-try-restore'), 'and the button goes').toHaveCount(0);

  await page.getByTestId('lesson-try-open').click();
  await expect(page, '«Open in the editor» makes a project and opens it').toHaveURL(/\/editor\/\d+/, { timeout: wait(30_000) });
});

test('«Try it»: a broken statement still runs, and says where it is', async ({ page }) => {
  // User decision 2026-12-13: rule 26 runs it, but never silently.
  await page.goto('/learn/combinational/03-full-adder');
  await expect(page.getByTestId('lesson-try'), '«Try it» shows').toBeVisible({ timeout: wait(20_000) });
  await expect.poll(() => tryCode(page).catch(() => ''), { message: 'the sample should load in «Try it»', timeout: wait(15_000) }).toMatch(/entity/i);
  const lines = (await tryCode(page)).split('\n');
  const at = lines.findIndex((l) => l.includes('cout <= t(4);'));
  expect(at, `the 4-bit adder sample should have «cout <= t(4);» to break; it reads:\n${lines.join('\n')}`).toBeGreaterThanOrEqual(0);
  lines[at] = lines[at].replace('cout <= t(4);', 'cout <= t(4) and ;');
  await tryCode(page, lines.join('\n'));
  await page.getByTestId('lesson-try-run').click();

  const notices = page.getByTestId('lesson-try-notices');
  await expect(notices, 'a broken statement warns').toBeVisible({ timeout: wait(30_000) });
  const text = (await notices.innerText()).replace(/\s+/g, ' ');
  expect(text, `the notice should point at line ${at + 1}: «${text}»`).toContain(`:${at + 1}:`);
  await expect(page.getByTestId('lesson-try-waves'), 'and the rest of the design still runs (rule 26)').toBeVisible();
  await expect(page.getByTestId('lesson-try-error'), 'it is a notice, not a failed load').toHaveCount(0);
});

test('a concept: the player steps, a wrong answer explains and lets retry, the right one marks it done', async ({ page }) => {
  await openLearn(page);
  const before = await meter(page, 'concepts');

  await page.goto('/concepts/m-execution-models/01-what-does-run-mean');
  const player = page.getByTestId('exec-player');
  await expect(player, 'the concept has its player').toBeVisible({ timeout: wait(20_000) });
  const step = page.getByTestId('exec-player-step');
  await expect(step, 'the player starts at step 1').toHaveText(/^1 \/ \d+$/);
  await player.getByRole('button', { name: /step forward/i }).click();
  await expect(step, '«Step forward» advances one step').toHaveText(/^2 \/ \d+$/);
  await player.getByRole('button', { name: /restart/i }).click();
  await expect(step, '«Restart» goes back to step 1').toHaveText(/^1 \/ \d+$/);

  const quiz = page.getByTestId('quizlet');
  await quiz.locator('input[value="a"]').check();
  await page.getByTestId('quizlet-check').click();
  await expect(page.getByTestId('quizlet-feedback'), 'a wrong answer says so').toHaveAttribute('data-correct', 'false');
  await expect(page.getByTestId('lesson-complete'), 'a wrong answer does not mark it done').toHaveAttribute('aria-pressed', 'false');
  await page.getByTestId('quizlet-retry').click();
  await quiz.locator('input[value="c"]').check();
  await page.getByTestId('quizlet-check').click();
  await expect(page.getByTestId('quizlet-feedback'), 'the right answer says so').toHaveAttribute('data-correct', 'true');
  await expect(page.getByTestId('lesson-complete'), 'and marks the concept done').toHaveAttribute('aria-pressed', 'true');

  await openLearn(page);
  expect(await meter(page, 'concepts'), 'the concepts meter counts it').toEqual({ done: before.done + 1, total: before.total });
  await page.goto('/concepts/m-execution-models/01-what-does-run-mean');
  await page.getByTestId('lesson-complete').click();
  await expect(page.getByTestId('lesson-complete'), 'put back as not done').toHaveAttribute('aria-pressed', 'false');
});

test('a block exercise: a wrong program gives a hint, the right one three stars and done, kept as the best', async ({ page }) => {
  await page.goto('/concepts/exercise/e1-sequential-pizza');
  await expect(page.getByTestId('exercise-page')).toBeVisible({ timeout: wait(20_000) });
  const ws = page.locator('[id^="kmila-blockly-"]').first();
  await expect(ws, 'the block editor should be there').toBeVisible({ timeout: wait(15_000) });
  await expect(page.getByTestId('lesson-complete'), 'the exercise starts not done').toHaveAttribute('aria-pressed', 'false');

  const id = await ws.getAttribute('id');
  expect(id, 'the workspace div has an id').toBeTruthy();
  // The program goes in through the editor's own load (kmila-blocks.js), as a saved workspace would.
  const load = (steps: string[]) => page.evaluate(([wsId, s]) => {
    let next: any = undefined;
    for (const step of [...(s as string[])].reverse())
      next = { type: 'kmila_recipe_step', fields: { STEP: step }, ...(next ? { next: { block: next } } : {}) };
    const ok = (window as any).kmilaBlocklyLoad(wsId, JSON.stringify({ blocks: { languageVersion: 0, blocks: [{ ...next, x: 20, y: 20 }] } }));
    if (!ok) throw new Error(`kmilaBlocklyLoad(${wsId}) refused the program`);
  }, [id!, steps] as const);
  await load(['knead', 'cheese', 'sauce', 'bake', 'serve']);
  await page.getByTestId('exercise-run').click();
  await expect(page.getByTestId('exercise-result'), 'cheese before sauce misses the goal').toHaveAttribute('data-ok', 'false', { timeout: wait(15_000) });
  await expect(page.getByTestId('exercise-hint'), 'a miss shows the first hint').toContainText('1/3');
  await expect(page.getByTestId('exec-player'), 'and replays the program').toBeVisible();

  await load(['knead', 'sauce', 'cheese', 'bake', 'serve']);
  await page.getByTestId('exercise-run').click();
  await expect(page.getByTestId('exercise-result'), 'the classic order meets the goal').toHaveAttribute('data-ok', 'true', { timeout: wait(15_000) });
  await expect(page.getByTestId('exercise-stars'), 'with no extra step: three stars').toHaveAttribute('data-stars', '3');
  await expect(page.getByTestId('lesson-complete'), 'meeting the goal marks it done').toHaveAttribute('aria-pressed', 'true');

  await page.reload();
  await expect(page.getByTestId('exercise-best'), 'the best stars are kept on this device').toHaveAttribute('data-stars', '3', { timeout: wait(15_000) });
  await page.getByTestId('lesson-complete').click();
  await expect(page.getByTestId('lesson-complete'), 'put back as not done').toHaveAttribute('aria-pressed', 'false');
});
