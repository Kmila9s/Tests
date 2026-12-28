import * as fs from 'fs';
import * as path from 'path';
import type { Page } from '@playwright/test';
import { test, expect, wait } from '../../../fixtures/func';
import { readState, dataRoot } from '../../../fixtures/funcServer';
import { COUNTER, HALF_ADDER, designReady, type EditorCtx } from '../../../helpers/funcEditor';

/**
 * A save is of the file that was active when Ctrl+S was pressed (2026-12-28, found by the homelab's CI, job 6589). The
 * server asks the browser for the text and writes it, so on a slow connection another tab can be active before it ends:
 * the save, its «saved» mark and the change event must keep to the first file. Here every message takes `LAG` ms.
 */

const LAG = 150;

async function slowConnection(page: Page) {
  await page.routeWebSocket(/_blazor/, (ws) => {
    const server = ws.connectToServer();
    ws.onMessage((m) => { setTimeout(() => server.send(m), LAG); });
    server.onMessage((m) => { setTimeout(() => ws.send(m), LAG); });
  });
}

function onDisk(ctx: EditorCtx, file: string): string {
  const root = path.join(dataRoot(readState().home), 'Projects');
  const folder = fs.readdirSync(root).find((d) => d.startsWith(ctx.name.replace(/-/g, '_')));
  expect(folder, `a folder of «${ctx.name}» under ${root}: ${fs.readdirSync(root).join(', ')}`).toBeDefined();
  return path.join(root, folder!, file);
}

const tab = (page: Page, file: string) => page.locator('.editor-tab', { hasText: file });
const row = (ctx: EditorCtx, file: string) => ctx.editor.files.fileRowByName(file).locator('.file-row__name');

test('a save keeps to its file when another tab opens before it ends', async ({ page }) => {
  await slowConnection(page);
  const ctx = await designReady(page, 'c3-lag');
  await expect.poll(() => fs.readFileSync(onDisk(ctx, ctx.file), 'utf8'), { message: `«${ctx.file}» saved on disk`, timeout: wait(10_000) }).toBe(HALF_ADDER);
  const notes = await ctx.editor.files.createFile('notes', 'txt');
  await ctx.editor.files.openFile(notes);
  const text = 'notes about the half adder\n';
  await ctx.monaco.setValue(text);
  await expect(page.getByTestId('editor-save'), `the edit marks «${notes}» as changed`).toBeVisible({ timeout: wait(5_000) });

  await ctx.monaco.saveWithShortcut();
  await row(ctx, ctx.file).click(); // at once: the save is still on its way

  await expect(tab(page, ctx.file), `«${ctx.file}» becomes the active tab`).toHaveClass(/is-active/, { timeout: wait(10_000) });
  await expect.poll(() => fs.readFileSync(onDisk(ctx, notes), 'utf8'), { message: `«${notes}» on disk should be what was saved`, timeout: wait(10_000) }).toBe(text);
  await expect(tab(page, notes), `«${notes}» was saved: no unsaved mark`).not.toHaveClass(/is-dirty/, { timeout: wait(5_000) });
  await expect(tab(page, ctx.file), `«${ctx.file}» was not touched: no unsaved mark`).not.toHaveClass(/is-dirty/);
  expect(fs.readFileSync(onDisk(ctx, ctx.file), 'utf8'), `«${ctx.file}» on disk keeps its own text`).toBe(HALF_ADDER);
});

test('an edit marks its own file as changed when another tab opens at once', async ({ page }) => {
  await slowConnection(page);
  const ctx = await designReady(page, 'c3-mark');
  const notes = await ctx.editor.files.createFile('notes', 'txt');
  await ctx.editor.files.openFile(notes);
  await ctx.monaco.setValue('not saved\n');
  await row(ctx, ctx.file).click(); // at once: the change event is still on its way

  await expect(tab(page, ctx.file), `«${ctx.file}» becomes the active tab`).toHaveClass(/is-active/, { timeout: wait(10_000) });
  await expect(tab(page, notes), `«${notes}» was edited and not saved: it keeps its mark`).toHaveClass(/is-dirty/, { timeout: wait(10_000) });
  await page.waitForTimeout(4 * LAG); // a late mark on the wrong tab would arrive by now
  await expect(tab(page, ctx.file), `«${ctx.file}» was not edited: no unsaved mark`).not.toHaveClass(/is-dirty/);
});

test('what is typed while a save is on its way stays unsaved', async ({ page }) => {
  await slowConnection(page);
  const ctx = await designReady(page, 'c3-type');
  const notes = await ctx.editor.files.createFile('notes', 'txt');
  await ctx.editor.files.openFile(notes);
  await ctx.monaco.setValue('first\n');
  await expect(page.getByTestId('editor-save'), `the edit marks «${notes}» as changed`).toBeVisible({ timeout: wait(5_000) });
  await ctx.monaco.saveWithShortcut();
  await page.waitForTimeout(3 * LAG); // the text was read and the save goes on
  await page.keyboard.type('x');

  await expect.poll(() => fs.readFileSync(onDisk(ctx, notes), 'utf8'), { message: `«${notes}» saved on disk`, timeout: wait(10_000) }).toMatch(/first/);
  await page.waitForTimeout(8 * LAG); // every message of the save and of the edit has arrived
  const saved = fs.readFileSync(onDisk(ctx, notes), 'utf8') === await ctx.monaco.getValue();
  const dirty = /is-dirty/.test((await tab(page, notes).getAttribute('class')) ?? '');
  expect(dirty, `the disk has ${saved ? 'all' : 'not all'} of the editor's text, so the unsaved mark should ${saved ? 'not ' : ''}show`).toBe(!saved);
});

test('saving a file does not store the blocks of another one as its own', async ({ page }) => {
  const ctx = await designReady(page, 'c3-side');
  await page.getByTestId('view-blocks').click();
  await expect(page.getByTestId('view-blocks'), `«${ctx.file}» opens in Blocks`).toHaveAttribute('aria-selected', 'true');
  await page.getByTestId('view-code').click();
  const cnt = await ctx.editor.files.createFile('cnt', 'vhdl');
  await ctx.editor.files.openFile(cnt);
  await ctx.monaco.setValue(COUNTER);
  await expect(page.getByTestId('editor-save'), `the edit marks «${cnt}» as changed`).toBeVisible({ timeout: wait(5_000) });
  await ctx.monaco.saveWithShortcut();
  await expect(page.getByTestId('editor-save'), `«${cnt}» should be saved`).toBeHidden({ timeout: wait(5_000) });

  // Its own blocks, not the half adder's that the canvas still held when it was saved.
  await page.getByTestId('view-blocks').click();
  await expect(page.getByTestId('view-blocks'), `«${cnt}» opens in Blocks`).toHaveAttribute('aria-selected', 'true');
  const sidecar = onDisk(ctx, 'cnt.bvhdl');
  const blocks = fs.existsSync(sidecar) ? fs.readFileSync(sidecar, 'utf8') : '';
  expect(blocks, `«cnt.bvhdl» should not hold the half adder's blocks`).not.toMatch(/half_adder/i);
});
