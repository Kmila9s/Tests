import * as fs from 'fs';
import * as path from 'path';
import { Page } from '@playwright/test';
import { test, expect, wait } from '../../../fixtures/func';
import { Monaco } from '../../../pageobjects/Monaco';
import { HALF_ADDER, newEditor, pickFpga, simulate } from '../../../helpers/funcEditor';
import { layoutProblems } from '../../../helpers/layoutCheck';

/**
 * UI2-C11 · the phone (390×844, touch; project func-movil, tests tagged @movil): create a project, simulate it,
 * read its waves, submit a practice exercise and open a lesson, checking the layout (rule 27: nothing overflows,
 * nothing is covered or cut off, every control at least 44×44) at every step.
 */
test.describe.configure({ mode: 'serial' });

const PRACTICE = path.join(__dirname, '../../../../../App/Kmila/Kmila.Shared/wwwroot/Practice');

/**
 * Fails with every layout problem of the step, each naming its element and numbers. A toast covering a control is
 * not one: it is a passing notice laid over the page on purpose and it goes away (its own close button is checked).
 */
async function expectLayout(page: Page, step: string) {
  const problems = (await layoutProblems(page)).filter((p) => !/tapado por \w+\.kmila-toast/.test(p));
  expect(problems, `phone layout at «${step}» (${page.url()}):\n${problems.join('\n')}`).toEqual([]);
}

test('@movil a new project is written, simulated and its waves read on the phone', async ({ page }) => {
  await page.goto('/');
  await expectLayout(page, 'home');
  const ctx = await newEditor(page, 'movil');
  // On the phone the files are a drawer that closes on its own: write the design into the open main.vhd.
  await page.keyboard.press('Escape');
  await expect(page.locator('.k-drawer.is-open'), 'no drawer should stay over the editor').toHaveCount(0);
  // main.vhd loads after Monaco is ready: writing before it shows would be overwritten by the load.
  await expect.poll(() => ctx.monaco.getValue(), { message: 'main.vhd should open with its scaffold', timeout: wait(15_000) })
    .toContain('Empty scaffold');
  await ctx.monaco.setValue(HALF_ADDER);
  await expect(page.getByTestId('editor-save'), 'the edit should mark main.vhd as changed').toBeVisible({ timeout: wait(5_000) });
  await ctx.monaco.saveWithShortcut();
  await expect(page.getByTestId('editor-save'), 'main.vhd should be saved').toBeHidden({ timeout: wait(5_000) });
  await pickFpga(page, ctx);
  await expectLayout(page, 'editor with the design saved');
  await simulate(page, ctx, 's');
  await expect(page.locator('[data-testid="wave-label"][title="c"]'), 'the waves list «c» too').toBeVisible();
  await expectLayout(page, 'waves after the run');
});

test('@movil a practice exercise is submitted and graded on the phone', async ({ page }) => {
  await page.goto('/practice');
  await expect(page.getByTestId('practice-card-m1-xor-gate'), 'the catalog lists the XOR gate').toBeVisible({ timeout: wait(20_000) });
  await expectLayout(page, 'practice catalog');
  await page.goto('/practice/m1-xor-gate');
  await expect(page.getByTestId('practice-view'), '/practice/m1-xor-gate should open the exercise').toBeVisible({ timeout: wait(20_000) });
  const monaco = new Monaco(page);
  await monaco.waitForReady();
  await expectLayout(page, 'practice exercise');
  await monaco.setValue(fs.readFileSync(path.join(PRACTICE, 'm1-from-zero/easy/04-xor-gate/solution.vhdl'), 'utf8'));
  await page.getByTestId('practice-submit').click();
  const verdict = page.getByTestId('practice-verdict');
  await expect(verdict, 'the reference solution should be graded «Solved»').toHaveAttribute('data-kind', 'Solved', { timeout: wait(60_000) });
  // A closed <details> keeps its content's boxes in this Chromium, so the history is opened before it is checked.
  await page.getByTestId('practice-history').locator('summary').tap();
  await expect(page.getByTestId('practice-history-load').first(), 'the history should open on a tap').toBeVisible();
  await expectLayout(page, 'practice verdict with the history open');
});

test('@movil a lesson opens, reads and moves to the next one on the phone', async ({ page }) => {
  await page.goto('/learn');
  await expect(page.getByTestId('learn-progress-lessons'), 'Aprender should show its progress').toBeVisible({ timeout: wait(20_000) });
  await expectLayout(page, 'learn map');
  await page.goto('/learn/digital-fundamentals/02-boolean-algebra');
  const heading = page.locator('h1').first();
  await expect(heading, 'the lesson should show its title').toBeVisible({ timeout: wait(20_000) });
  const title = await heading.innerText();
  await expectLayout(page, 'lesson');
  await page.getByTestId('lesson-next').tap();
  await expect(page, 'the next lesson should open').toHaveURL(/03-logic-gates/, { timeout: wait(20_000) });
  await expect(heading, `the title should change from «${title}»`).not.toHaveText(title);
  await expectLayout(page, 'next lesson');
});
