import { expect, Locator, Page } from '@playwright/test';

/**
 * HomePage — `/` (Kmila.Shared/Pages/Home.razor) and the shell's rail and account menu
 * (Layout/AppRail.razor, Layout/AccountMenu.razor). Selectors are data-testids.
 *
 * Inicio has three states: first use (no projects: `home-first`), Simple (`home-continue` with the
 * last opened project and `home-recent`), Advanced (`home-launcher`: a keyboard listbox
 * `home-options` and the preview `home-preview`).
 */
export class HomePage {
  readonly root: Locator;
  readonly first: Locator;
  readonly continueCard: Locator;
  readonly recent: Locator;
  readonly launcher: Locator;
  readonly options: Locator;
  readonly preview: Locator;
  readonly examplesDrawer: Locator;
  readonly rail: Locator;

  constructor(readonly page: Page) {
    this.root = page.getByTestId('home');
    this.first = page.getByTestId('home-first');
    this.continueCard = page.getByTestId('home-continue');
    this.recent = page.getByTestId('home-recent');
    this.launcher = page.getByTestId('home-launcher');
    this.options = page.locator('[data-testid^="home-option-"]');
    this.preview = page.getByTestId('home-preview');
    this.examplesDrawer = page.locator('[data-testid="home-examples-drawer"].is-open');
    this.rail = page.getByTestId('app-rail');
  }

  async goto() {
    await this.page.goto('/');
    await expect(this.root, 'Inicio (/) should render its page').toBeVisible({ timeout: 15_000 });
  }

  railItem(id: 'home' | 'projects' | 'learn' | 'practice' | 'settings'): Locator {
    return this.page.getByTestId(`rail-${id}`);
  }

  /** Opens the account menu and one of its entries (they live in a popover). */
  async account(entry: 'theme' | 'language' | 'about' | 'sign-in') {
    await this.page.getByTestId('account-menu').click();
    await this.page.getByTestId(`account-${entry}`).click();
  }
}
