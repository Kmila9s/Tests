import type { APIRequestContext, Page } from '@playwright/test';
import { test, expect, wait } from '../../../fixtures/func';
import { FUNC_URL } from '../../../fixtures/funcServer';
import { HALF_ADDER, designReady } from '../../../helpers/funcEditor';

/**
 * UI2-F3 · an agent uses the open Kmila through /mcp (MCP over HTTP), as the user allowed in Settings › Agents. What
 * it writes is not applied by itself: it waits in «Changes outside Kmila» marked «Agent» (F1). The band shows what it
 * does, and «Stop» refuses it until «Resume». Here the agent is this test, speaking JSON-RPC.
 */

interface Mcp { status: number; result?: any; error?: string; text: string }

/** One JSON-RPC call to /mcp; the answer may come as JSON or as a server-sent event. */
async function mcp(request: APIRequestContext, token: string | null, method: string, params: object = {}): Promise<Mcp> {
  const res = await request.post(`${FUNC_URL}/mcp`, {
    headers: {
      'Content-Type': 'application/json',
      Accept: 'application/json, text/event-stream',
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
    },
    data: { jsonrpc: '2.0', id: 1, method, params },
  });
  const text = await res.text();
  const json = text.trimStart().startsWith('{') ? text
    : text.split('\n').filter((l) => l.startsWith('data:')).map((l) => l.slice(5).trim()).pop() ?? '';
  let parsed: any;
  try { parsed = json ? JSON.parse(json) : undefined; } catch { parsed = undefined; }
  return { status: res.status(), result: parsed?.result, error: parsed?.error?.message ?? parsed?.detail, text };
}

/** Calls a tool; returns its parsed result, or its error text when the tool failed. */
async function tool(request: APIRequestContext, token: string, name: string, args: object) {
  const r = await mcp(request, token, 'tools/call', { name, arguments: args });
  expect(r.status, `tools/call ${name} should reach the server: ${r.text}`).toBe(200);
  const content = (r.result?.content ?? []).map((c: any) => c.text ?? '').join('');
  return { isError: r.result?.isError === true, content, data: r.result?.isError ? undefined : safeJson(content) };
}

const safeJson = (s: string) => { try { return JSON.parse(s); } catch { return s; } };

async function setAgents(page: Page, on: boolean): Promise<string | null> {
  await page.goto('/settings');
  const card = page.getByTestId('settings-agents');
  await expect(card, 'Kmila.Web shows Settings › Agents').toBeVisible({ timeout: wait(15_000) });
  const toggle = page.getByTestId('settings-agents-enable');
  if ((await toggle.getAttribute('aria-checked')) !== String(on)) await toggle.click();
  await expect(toggle).toHaveAttribute('aria-checked', String(on), { timeout: wait(5_000) });
  if (!on) return null;
  await expect(page.getByTestId('settings-agents-url'), 'the address of /mcp is shown').toContainText('/mcp');
  await page.context().grantPermissions(['clipboard-read', 'clipboard-write'], { origin: FUNC_URL });
  await page.getByTestId('settings-agents-token-copy').click();
  // The click goes to the server and comes back to write the clipboard: on a loaded machine that is after the first read.
  let token = '';
  await expect.poll(async () => (token = await page.evaluate(() => navigator.clipboard.readText())).length,
    { message: 'the token was generated and copied', timeout: wait(5_000) }).toBeGreaterThan(20);
  return token;
}

test('an agent reads, writes and runs a project; its change waits for the user, marked «Agent»; Stop refuses it', async ({ page, request }) => {
  const ctx = await designReady(page, 'f3-agent');
  const editorUrl = page.url();

  const off = await mcp(request, null, 'tools/list');
  expect(off.status, `agents are off by default: ${off.text}`).toBe(503);

  const token = await setAgents(page, true);
  try {
    expect((await mcp(request, null, 'tools/list')).status, 'without the token the call is refused').toBe(401);
    const list = await mcp(request, token, 'tools/list');
    const names = (list.result?.tools ?? []).map((t: any) => t.name).sort();
    // UI2-G2 (P21): a Kmila.Web built with KmilaHardware beside it also has the board's tools, all four.
    const board = names.includes('kmila_board_status') ? ['kmila_board_connect', 'kmila_board_status', 'kmila_fpga', 'kmila_pinmap_check'] : [];
    expect(names, `the agent's tools: ${list.text}`).toEqual(['kmila_editor', 'kmila_list_files', 'kmila_list_projects',
      'kmila_read_file', 'kmila_signal_values', 'kmila_simulate', 'kmila_write_file', ...board].sort());

    await page.goto(editorUrl);
    await expect(page.getByTestId('editor-topbar'), 'back in the editor').toBeVisible({ timeout: wait(15_000) });

    const projects = await tool(request, token!, 'kmila_list_projects', {});
    const project = (projects.data as any[]).find((p) => p.name === ctx.name);
    expect(project, `the project «${ctx.name}» is listed: ${projects.content}`).toBeDefined();
    expect(project.openInEditor, 'and it is open in the editor').toBe(true);
    await expect(page.getByTestId('agent-band'), 'the band says an agent is using Kmila').toBeVisible({ timeout: wait(10_000) });

    const read = await tool(request, token!, 'kmila_read_file', { projectId: project.id, path: ctx.file });
    expect(read.data?.text, `the agent reads the disk: ${read.content}`).toContain('entity');

    const agentText = '-- written by an agent\n' + HALF_ADDER;
    const write = await tool(request, token!, 'kmila_write_file', { projectId: project.id, path: ctx.file, text: agentText });
    expect(write.isError, `the write goes to disk: ${write.content}`).toBe(false);
    await page.evaluate(() => window.dispatchEvent(new Event('focus')));
    await expect(page.getByTestId('external-banner'), 'the agent\'s change waits for the user').toBeVisible({ timeout: wait(15_000) });
    await page.getByTestId('external-review').click();
    const item = page.locator(`[data-testid="external-change"][data-path="${ctx.file}"]`);
    await expect(item, 'listed as changed outside').toHaveAttribute('data-state', 'ChangedOutside', { timeout: wait(10_000) });
    await expect(item.getByTestId('external-change-agent'), 'and marked «Agent»').toBeVisible();
    await page.keyboard.press('Escape');

    const run = await tool(request, token!, 'kmila_simulate', { projectId: project.id, durationNs: 100 });
    expect(run.isError, `the run works on the disk: ${run.content}`).toBe(false);
    expect(run.data?.ok, `and ends cleanly: ${run.content}`).toBe(true);
    const signal = (run.data?.signals ?? [])[0]?.name;
    const values = await tool(request, token!, 'kmila_signal_values', { projectId: project.id, signal });
    expect(values.isError, `the agent reads «${signal}» of that run: ${values.content}`).toBe(false);

    const open = await tool(request, token!, 'kmila_editor', { projectId: project.id, action: 'show_view', view: 'code' });
    expect(open.isError, `the agent acts in the editor: ${open.content}`).toBe(false);

    // A change someone else made waits for the user: the agent may not write over it.
    const other = 'notes.md';
    await tool(request, token!, 'kmila_write_file', { projectId: project.id, path: other, text: '# by the agent\n' });
    const again = await tool(request, token!, 'kmila_write_file', { projectId: project.id, path: other, text: '# again\n' });
    expect(again.isError, `the agent may rewrite its own pending change: ${again.content}`).toBe(false);

    await page.getByTestId('agent-band-stop').click();
    await expect(page.getByTestId('agent-band-resume'), 'stopped, the band offers Resume').toBeVisible({ timeout: wait(5_000) });
    const stopped = await mcp(request, token, 'tools/list');
    expect(stopped.status, `a stopped agent is refused: ${stopped.text}`).toBe(503);
    expect(stopped.text, 'and told why').toContain('stopped');
    await page.getByTestId('agent-band-resume').click();
    await expect(page.getByTestId('agent-band-stop'), 'resumed, the band offers Stop again').toBeVisible({ timeout: wait(5_000) });
    expect((await mcp(request, token, 'tools/list')).status, 'Resume lets it go on').toBe(200);
  } finally {
    // The instance is shared with the other tests: leave agents off (and the band hidden) as they were.
    await setAgents(page, false);
  }
  await page.goto(editorUrl);
  await expect(page.getByTestId('agent-band'), 'with agents off the band is gone').toBeHidden({ timeout: wait(10_000) });
});

test('@movil on the phone Settings › Agents and the band fit the screen, and Stop is in reach', async ({ page, request }) => {
  const token = await setAgents(page, true);
  try {
    const noOverflow = () => page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth + 1);
    expect(await noOverflow(), 'Settings › Agents (address and command) wraps instead of overflowing').toBe(true);
    await tool(request, token!, 'kmila_list_projects', {});
    await page.goto('/');
    const band = page.getByTestId('agent-band');
    await expect(band, 'the band shows on the phone too').toBeVisible({ timeout: wait(10_000) });
    expect(await noOverflow(), 'the band fits the screen').toBe(true);
    const stop = page.getByTestId('agent-band-stop');
    const box = await stop.boundingBox();
    expect(box && box.height >= 44, `Stop is a touch target of at least 44 px (got ${box?.height})`).toBe(true);
    await stop.click();
    await expect(page.getByTestId('agent-band-resume')).toBeVisible({ timeout: wait(5_000) });
  } finally {
    await setAgents(page, false);
  }
});
