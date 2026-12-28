import type { Page } from '@playwright/test';

/**
 * Makes every message between the browser and the server take `ms` each way, in order, as on a slow network. Blazor
 * Server lets clicks and renders in at every `await` of a browser call, so what races on a slow connection shows every
 * time. Call it before the first navigation.
 */
export async function slowConnection(page: Page, ms: number) {
  await page.routeWebSocket(/_blazor/, (ws) => {
    const server = ws.connectToServer();
    ws.onMessage((m) => { setTimeout(() => server.send(m), ms); });
    server.onMessage((m) => { setTimeout(() => ws.send(m), ms); });
  });
}
