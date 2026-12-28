import { test, expect, unique, wait } from '../../../fixtures/func';
import { designReady, simulate } from '../../../helpers/funcEditor';
import { HomePage } from '../../../pageobjects/HomePage';
import { ProjectsPage } from '../../../pageobjects/ProjectsPage';

/**
 * UI2-C1 · first use, the rail, the account menu and Inicio (Simple and Advanced).
 * The suite's instance starts empty, so this file runs first (c01) and its first test sees the
 * first-use state of a new installation.
 */
test.describe.configure({ mode: 'serial' });

test('first use: with no projects, Inicio offers create, an example and learning', async ({ page }) => {
  const home = new HomePage(page);
  await home.goto();
  await expect(home.first, 'a new installation (no projects) should show the first-use block').toBeVisible();
  await expect(page.getByTestId('home-first-new')).toHaveAttribute('href', '/projects/create');

  await page.getByTestId('home-first-example').click();
  await expect(home.examplesDrawer, '«Open an example» should open the examples drawer').toBeVisible();
  const cards = home.examplesDrawer.locator('button.examples-gallery-card[data-example-id]');
  await expect.poll(() => cards.count(), { message: 'the examples drawer should list the built-in examples' }).toBeGreaterThan(3);
  // The drawer listens to the keyboard once it has taken the focus.
  await expect(home.examplesDrawer.locator(':focus'), 'the open drawer takes the focus').toHaveCount(1);
  await page.keyboard.press('Escape');
  await expect(home.examplesDrawer, 'Esc should close the examples drawer').toBeHidden();

  await page.getByTestId('home-first-learn').click();
  await expect(page, '«Learn from zero» should go to /learn').toHaveURL(/\/learn$/);
  await expect(page.getByTestId('learn-page')).toBeVisible();
});

test('the rail goes to each place and marks it as the current one', async ({ page }) => {
  const home = new HomePage(page);
  await home.goto();
  const places = [
    ['projects', /\/projects$/, 'projects-page'],
    ['learn', /\/learn$/, 'learn-page'],
    ['practice', /\/practice$/, 'practice-page'],
    ['settings', /\/settings$/, 'settings-page'],
    ['home', /\/$/, 'home'],
  ] as const;
  for (const [id, url, pageId] of places) {
    await home.railItem(id).click();
    await expect(page, `rail «${id}» should navigate`).toHaveURL(url);
    await expect(page.getByTestId(pageId), `rail «${id}» should show its page (${pageId})`).toBeVisible();
    await expect(home.railItem(id), `rail «${id}» should be marked as the current place`).toHaveAttribute('aria-current', 'page');
    const current = await home.rail.locator('[aria-current="page"]').count();
    expect(current, `only one rail item should be current on ${id}`).toBe(1);
  }
  // Pages under a place keep it lit: the logs belong to settings, the concepts to learn.
  await page.goto('/logs');
  await expect(home.railItem('settings'), '/logs should keep «settings» current').toHaveAttribute('aria-current', 'page');
  await page.goto('/concepts');
  await expect(page, '/concepts redirects to the tracks of /learn').toHaveURL(/\/learn#pistas$/);
  await expect(home.railItem('learn'), '/learn#pistas should keep «learn» current').toHaveAttribute('aria-current', 'page');
});

test('account menu: theme, language and about', async ({ page }) => {
  const home = new HomePage(page);
  await home.goto();
  const html = page.locator('html');
  const before = await html.getAttribute('data-bs-theme');

  await home.account('theme');
  await page.getByTestId('account-theme-light').click();
  await expect(html, 'the light theme should apply at once').toHaveAttribute('data-bs-theme', 'light');
  await home.account('theme');
  await page.getByTestId('account-theme-dark').click();
  await expect(html, 'the dark theme should apply at once').toHaveAttribute('data-bs-theme', 'dark');
  if (before && before !== 'dark') {
    await home.account('theme');
    await page.getByTestId(`account-theme-${before}`).click();
  }

  const railHome = home.railItem('home');
  const english = (await railHome.innerText()).trim();
  await home.account('language');
  await page.getByTestId('language-es').click();
  await expect(railHome, `switching to Spanish should translate the rail (was «${english}»)`).toHaveText(/Inicio/);
  await home.account('language');
  await page.getByTestId('language-en').click();
  await expect(railHome, 'switching back to English should restore the rail').toHaveText(english);

  await home.account('about');
  await expect(page, '«About» should open Settings at its about section').toHaveURL(/\/settings#about$/);
  await expect(page.getByTestId('settings-about')).toBeVisible();
  await expect(page.getByTestId('settings-about-version'), 'the about section should show the version').not.toBeEmpty();
});

test('Simple: «Continue» shows the last opened project and the others are recent', async ({ page }) => {
  const projects = new ProjectsPage(page);
  const a = unique('c1-a'), b = unique('c1-b');
  await projects.createProject(a);
  await projects.createProject(b);
  await projects.openProject(a);              // a is now the last opened one
  await expect(page.getByTestId('editor-topbar')).toBeVisible({ timeout: wait(15_000) });

  const home = new HomePage(page);
  await home.railItem('home').click();   // the rail, not page.goto: see c02 «the last opened project comes first»
  await expect(home.root).toBeVisible();
  await expect(home.first, 'with projects the first-use block goes away').toHaveCount(0);
  await expect(home.continueCard, '«Continue» should name the last opened project').toContainText(a);
  await expect(home.recent.getByText(b), 'the other project should be in «Recent»').toBeVisible();

  await page.getByTestId('home-continue-open').click();
  await expect(page, '«Open» should open the last project in the editor').toHaveURL(/\/editor\/.+/);
  await expect(page.getByTestId('editor-topbar')).toContainText(a);
});

test.describe('Advanced', () => {
  test.use({ mode: 'advanced' });

  test('the launcher is a keyboard list with a preview of the selected project', async ({ page }) => {
    const home = new HomePage(page);
    await home.goto();
    await expect(home.launcher, 'Advanced Inicio is the launcher').toBeVisible();
    await expect.poll(() => home.options.count(), { message: 'the launcher should list the projects' }).toBeGreaterThanOrEqual(2);

    const first = home.options.nth(0), second = home.options.nth(1);
    await first.focus();
    await expect(first).toHaveAttribute('aria-selected', 'true');
    const firstName = (await first.locator('.home-option__name').innerText()).trim();
    await expect(home.preview, 'the preview should show the selected project').toContainText(firstName);
    await expect(page.getByTestId('home-run-none'), 'a project never run says so in the preview').toBeVisible();

    await page.keyboard.press('ArrowDown');
    await expect(second, 'ArrowDown should select the next project').toHaveAttribute('aria-selected', 'true');
    const secondName = (await second.locator('.home-option__name').innerText()).trim();
    await expect(home.preview).toContainText(secondName);

    await page.keyboard.press('Home');
    await expect(first, 'Home should select the first project').toHaveAttribute('aria-selected', 'true');

    await page.keyboard.press('Enter');
    await expect(page, 'Enter should open the selected project').toHaveURL(/\/editor\/.+/);
    await expect(page.getByTestId('editor-topbar')).toContainText(firstName);
  });
});

// UI2-E4: Inicio drew the whole last run in its miniature; a long run's changes ran together into solid bands.
test.describe('the last run in miniature', () => {
  test.use({ mode: 'simple' });

  const FAST = `library ieee;
use ieee.std_logic_1164.all;
entity e4_fast is
  port (q : out std_logic);
end entity;
architecture sim of e4_fast is
  signal clk : std_logic := '0';
begin
  clk <= not clk after 5 ns;
  q <= clk;
end architecture;
`;

  test('a long run shows its last stretch, and says which', async ({ page }) => {
    const ctx = await designReady(page, 'e4-long', 'fast', FAST);
    await page.getByTestId('editor-sim-chip').click();
    await page.getByTestId('sim-settings-time').fill('10');
    await page.getByTestId('sim-settings-time').press('Tab');
    await page.getByTestId('sim-settings-scale').selectOption('US');
    await page.keyboard.press('Escape');
    await simulate(page, ctx, 'q');

    const home = new HomePage(page);
    await home.goto();
    await expect(page.getByTestId('home-wave'), 'Inicio should show the last run in miniature').toBeVisible({ timeout: wait(15_000) });
    // 10 µs of a 10 ns clock is 2000 changes: the miniature shows the last ones and names the stretch.
    await expect(page.getByTestId('home-wave-window'), 'a long run should show its last stretch and say which («Last … of …»)')
      .toHaveText(/\S+.*\S+/);
    const longest = await page.locator('[data-testid="home-wave"] svg').evaluateAll((svgs) =>
      Math.max(...svgs.map((s) => s.innerHTML.length)));
    expect(longest, `a row of the miniature should stay small (decimated to its 400 px); the longest SVG has ${longest} characters`).toBeLessThan(40_000);
  });
});
