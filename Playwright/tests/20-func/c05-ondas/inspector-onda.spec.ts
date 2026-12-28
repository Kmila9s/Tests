import { test, expect } from '../../../fixtures/func';
import { designReady, simulate, COUNTER } from '../../../helpers/funcEditor';

/**
 * UI2-I5 · the inspector shows the chosen signal's wave alone over the whole run, with the cursor; a click on
 * it moves the cursor to that instant and opens the waves there. Advanced.
 */
test.use({ mode: 'advanced' });

test('the chosen signal\'s wave is in its inspector, follows the cursor and opens the waves where it is clicked', async ({ page }) => {
  const ctx = await designReady(page, 'c5-insp-onda', 'cnt', COUNTER);
  await ctx.run.openSimSettings();
  await page.getByTestId('sim-settings-time').fill('200');
  await page.getByTestId('sim-settings-time').press('Tab');
  await page.getByTestId('sim-settings-scale').selectOption('NS');
  await simulate(page, ctx, 'q');

  await page.locator('[data-testid="wave-label"][title="q"]').click();
  const summary = page.getByTestId('signal-summary');
  await expect(summary, 'choosing «q» in the waves should show it in the inspector').toBeVisible();
  const wave = summary.getByTestId('signal-wave');
  await expect(wave, 'the inspector should draw «q»\'s wave').toBeVisible();
  await expect(wave.locator('svg path'), 'with its trace').not.toHaveCount(0);

  const trace = wave.locator('svg').first();
  const box = (await trace.boundingBox())!;
  await page.mouse.click(box.x + box.width * 0.75, box.y + box.height / 2);
  const at = summary.locator('.ed-sig__value');
  await expect(at, 'a click at ¾ of the wave should put the cursor near 150 ns of the 200 ns run').toContainText(/1[45]\d(\.\d+)? ns/);
  const x = Number(await wave.locator('.wprev__cursor').getAttribute('x1'));
  expect(Math.abs(x - 300), `the cursor line should sit at ¾ of the strip (x≈300 of 400); it is at ${x}`).toBeLessThan(8);
  await expect(page.locator('.waveform-viewer__body').first(), 'and the waves should be open').toBeVisible();
});
