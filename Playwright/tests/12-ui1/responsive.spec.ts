import { test, expect, Browser, Page } from '@playwright/test';
import { layoutProblems } from '../../helpers/layoutCheck';

/**
 * UI1 — every screen at the five review sizes, in Simple and Advanced, with
 * touch emulated below 1100 px (rule 27). Each screen must show no overflow,
 * no control cut off or covered, 44 px targets on the phone layout, and a
 * shell that holds (helpers/layoutCheck.ts). Failures list every problem with
 * the element and its numbers.
 */
const SIZES = [
  { w: 390, h: 844 },
  { w: 844, h: 390 },
  { w: 768, h: 1024 },
  { w: 1024, h: 768 },
  { w: 1440, h: 900 },
];
const MODES = ['simple', 'advanced'] as const;
const PROJECT = 'UI1-Responsive';

/** The editor's project: found by name, or created once from the empty template. */
async function projectId(browser: Browser): Promise<string> {
  const page = await browser.newPage();
  try {
    await page.goto('/projects');
    await expect(page.getByTestId('projects-bar')).toBeVisible({ timeout: 15_000 });
    // The list loads after the bar: count rows only once it (or the empty state) is there.
    await expect(page.locator('[data-testid=projects-list], [data-testid=projects-empty]').first(),
      'the projects page showed neither its list nor its empty state').toBeVisible({ timeout: 15_000 });
    await expect(page.locator('.prj-row--skeleton'), 'the projects list kept its loading placeholders').toHaveCount(0, { timeout: 15_000 });
    const row = page.locator('[data-testid^="project-row-"]').filter({ has: page.locator('a', { hasText: PROJECT }) });
    if (await row.count() === 0) {
      await page.goto('/projects/create');
      await page.getByTestId('new-project-template-empty').click();
      await page.getByTestId('new-project-name').fill(PROJECT);
      await page.getByTestId('new-project-create').click();
      await page.waitForURL(/\/editor\/\d+/, { timeout: 15_000 });
      return page.url().match(/\/editor\/(\d+)/)![1];
    }
    const tid = await row.first().getAttribute('data-testid');
    return tid!.replace('project-row-', '');
  } finally {
    await page.close();
  }
}

/** The first exercise of the practice catalog (its ids come from the catalog). */
async function firstExercise(page: Page): Promise<string> {
  await page.goto('/practice');
  const link = page.locator('a[href*="/practice/"]').first();
  await expect(link).toBeVisible({ timeout: 15_000 });
  return (await link.getAttribute('href'))!;
}

for (const mode of MODES) {
  for (const { w, h } of SIZES) {
    test.describe(`${mode} ${w}×${h}`, () => {
      test.use({ viewport: { width: w, height: h }, hasTouch: w < 1100, isMobile: w < 800 });

      test('every screen holds its layout', async ({ page, browser }) => {
        test.setTimeout(240_000);
        const id = await projectId(browser);
        await page.addInitScript((m) => localStorage.setItem('kmila-ui-mode', m), mode);

        const errors: string[] = [];
        page.on('pageerror', (e) => errors.push(e.message));
        page.on('console', (m) => { if (m.type() === 'error') errors.push(m.text()); });

        const exercise = await firstExercise(page);
        const screens: { name: string; path: string; then?: (p: Page) => Promise<void> }[] = [
          { name: 'Inicio', path: '/' },
          { name: 'Proyectos', path: '/projects' },
          { name: 'Editor · Código', path: `/editor/${id}` },
          {
            name: 'Editor · Visual',
            path: `/editor/${id}`,
            then: async (p) => { await p.getByTestId('view-visual').click(); await p.waitForTimeout(1200); },
          },
          { name: 'Aprender', path: '/learn' },
          { name: 'Lección', path: '/learn/vhdl-basics/01-anatomy' },
          { name: 'Ejercicio de conceptos', path: '/concepts/exercise/e1-sequential-pizza' },
          { name: 'Práctica', path: '/practice' },
          { name: 'Ejercicio de práctica', path: exercise },
          { name: 'Ajustes', path: '/settings' },
          { name: 'Privacidad', path: '/privacy' },
          { name: 'Registros', path: '/logs' },
          { name: 'Fuentes', path: '/sources' },
        ];

        for (const s of screens) {
          await page.goto(s.path);
          await expect(page.locator('main.app-shell__main'), `${s.name} (${s.path}) did not render the shell`).toBeVisible({ timeout: 20_000 });
          await page.waitForTimeout(1200);
          if (s.then) await s.then(page);
          const problems = await layoutProblems(page);
          expect.soft(problems, `${s.name} (${s.path}) en ${mode} ${w}×${h}:\n  ${problems.join('\n  ')}`).toEqual([]);
        }
        expect(errors, `errores de consola en ${mode} ${w}×${h}:\n  ${errors.join('\n  ')}`).toEqual([]);
      });
    });
  }
}
