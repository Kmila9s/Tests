import { Page } from '@playwright/test';

/**
 * layoutCheck — the responsive checker of the redesign's review page
 * (Marketing/app-redesign/responsivo.html), ported to run inside the real app,
 * plus the shell checks UI1-H added. Each problem names the element and
 * gives its numbers, so a failure says what to fix (rule 25).
 *
 * It reports:
 *   - horizontal overflow of the page, and elements that leave the screen
 *     outside a panel that scrolls or clips them;
 *   - controls whose centre is on screen but cut off by a panel that does
 *     not scroll, or covered by another element (a fixed or sticky bar over
 *     content that can still scroll out from under it is fine);
 *   - on the phone layout (≤ 767 px wide), controls under 44 × 44 px, measured
 *     by what is actually touched: a stretched link by its card, a checkbox or
 *     radio together with its label (inline links inside running text are
 *     exempt, as WCAG 2.5.8 allows);
 *   - a single-line <select> whose chosen option does not fit its box (UI2-I6: the text was cut to a
 *     few letters), measured with the select's own font;
 *   - the shell: the document is never taller than the window (the scroller
 *     is `main.app-shell__main`), no part of a `KPageBar` spills out of it,
 *     the bar reaches both edges of `main`, and no `<article>` exists
 *     (blazor.bootstrap.css pads every `<article>` with !important).
 */
export async function layoutProblems(page: Page): Promise<string[]> {
  return page.evaluate(() => {
    const TOUCH_MAX = 767;
    const win = window;
    const doc = document;
    const W = win.innerWidth;
    const H = win.innerHeight;
    const problems: string[] = [];

    const describe = (el: Element) => {
      const tid = el.getAttribute('data-testid');
      const id = tid ? `[data-testid=${tid}]` : el.id ? '#' + el.id : el.classList.length ? '.' + [...el.classList].slice(0, 2).join('.') : '';
      const txt = (el.getAttribute('aria-label') || el.textContent || '').trim().replace(/\s+/g, ' ').slice(0, 28);
      return `${el.tagName.toLowerCase()}${id}${txt ? ` «${txt}»` : ''}`;
    };
    const shown = (el: Element) => {
      const cs = win.getComputedStyle(el);
      // opacity 0: hidden until focused (the skip link).
      if (cs.visibility === 'hidden' || cs.display === 'none' || cs.opacity === '0') return false;
      const r = el.getBoundingClientRect();
      return r.width > 0 && r.height > 0;
    };
    const clippedByAncestor = (el: Element) => {
      for (let p = el.parentElement; p && p !== doc.body; p = p.parentElement) {
        const ox = win.getComputedStyle(p).overflowX;
        if (ox === 'auto' || ox === 'scroll' || ox === 'hidden' || ox === 'clip') return true;
      }
      return false;
    };
    // Third-party widgets that draw their own hidden helpers (Monaco's textarea, its minimap…).
    const foreign = (el: Element) => !!el.closest('.monaco-editor, .monaco-aria-container, .k-sr-only, .k-sr-only-narrow, .visually-hidden');
    // pointer-events: none marks a control as inert by design (the block palette's sample fields).
    const inert = (el: Element) => win.getComputedStyle(el).pointerEvents === 'none';
    /** Distance the nearest scrolling ancestor can still scroll down. */
    const scrollLeft = (el: Element) => {
      for (let p = el.parentElement; p; p = p.parentElement) {
        const oy = win.getComputedStyle(p).overflowY;
        if (oy === 'auto' || oy === 'scroll') return p.scrollHeight - p.scrollTop - p.clientHeight;
      }
      return 0;
    };
    /** A fixed or sticky element (or inside one): a bar that stays put while the content scrolls. */
    const pinned = (el: Element) => {
      for (let p: Element | null = el; p && p !== doc.body; p = p.parentElement) {
        const pos = win.getComputedStyle(p).position;
        if (pos === 'fixed' || pos === 'sticky') return p;
      }
      return null;
    };
    /** The box a finger actually hits: a stretched link's card, a checkbox with its labels. */
    const touchBox = (el: Element) => {
      let r = el.getBoundingClientRect();
      const after = win.getComputedStyle(el, '::after');
      if (after.position === 'absolute' && after.content !== 'none' && (el as HTMLElement).offsetParent)
        r = (el as HTMLElement).offsetParent!.getBoundingClientRect();
      const labels = (el as HTMLInputElement).labels;
      if (labels) for (const l of Array.from(labels)) {
        const b = l.getBoundingClientRect();
        if (b.width > 0 && b.height > 0)
          r = new DOMRect(Math.min(r.left, b.left), Math.min(r.top, b.top),
            Math.max(r.right, b.right) - Math.min(r.left, b.left), Math.max(r.bottom, b.bottom) - Math.min(r.top, b.top));
      }
      return r;
    };
    /** A link inside a sentence: its parent also holds text of its own. */
    const inlineLink = (el: Element) => el.tagName === 'A' && Array.from(el.parentElement?.childNodes ?? [])
      .some((n) => n.nodeType === Node.TEXT_NODE && (n.textContent ?? '').trim().length > 0);
    const controls = 'button, a[href], select, input, textarea, [role="tab"], [role="radio"]';

    const sw = doc.scrollingElement!.scrollWidth;
    if (sw > W + 1) problems.push(`La página tiene scroll horizontal: mide ${sw} px de ancho en una ventana de ${W} px.`);
    const tall = doc.documentElement.scrollHeight - H;
    if (tall > 1) problems.push(`El documento mide ${tall} px más que la ventana: algo escapó del desplazamiento de main.`);

    doc.querySelectorAll('body *').forEach((el) => {
      if (foreign(el) || !shown(el)) return;
      const r = el.getBoundingClientRect();
      if ((r.right > W + 1 || r.left < -1) && !clippedByAncestor(el))
        problems.push(`${describe(el)} se sale de la pantalla: de x=${Math.round(r.left)} a x=${Math.round(r.right)} (ancho visible ${W} px).`);
    });

    doc.querySelectorAll(controls).forEach((el) => {
      if (foreign(el) || !shown(el) || inert(el)) return;
      const r = el.getBoundingClientRect();
      const cx = r.left + r.width / 2;
      const cy = r.top + r.height / 2;
      if (cx < 0 || cy < 0 || cx > W || cy > H) return;
      for (let p = el.parentElement; p && p !== doc.body; p = p.parentElement) {
        const cs = win.getComputedStyle(p);
        if (cs.overflowY === 'visible' && cs.overflowX === 'visible') continue;
        const pr = p.getBoundingClientRect();
        if (cx < pr.left || cx > pr.right || cy < pr.top || cy > pr.bottom) {
          // Outside a scrolling panel is fine (scrolling reaches it); outside one that does not scroll, it is unreachable.
          if (!/auto|scroll/.test(cs.overflowY + cs.overflowX)) problems.push(`${describe(el)} queda recortado por ${describe(p)} y no se puede tocar.`);
          return;
        }
      }
      const hit = doc.elementFromPoint(cx, cy);
      if (hit && !el.contains(hit) && !hit.closest('.k-drawer.is-open, .k-scrim, .k-pop, [popover]')) {
        const bar = pinned(hit);
        // Under a pinned bar but scrolling brings it out: reachable (the content scrolls beneath the bar).
        if (bar && !bar.contains(el) && scrollLeft(el) >= r.bottom - bar.getBoundingClientRect().top) return;
        problems.push(`${describe(el)} está tapado por ${describe(hit)} en (${Math.round(cx)}, ${Math.round(cy)}).`);
      }
    });

    const measure = doc.createElement('canvas').getContext('2d')!;
    doc.querySelectorAll('select').forEach((el) => {
      const sel = el as HTMLSelectElement;
      if (sel.multiple || sel.size > 1 || foreign(el) || !shown(el) || inert(el)) return;
      const cs = win.getComputedStyle(sel);
      measure.font = `${cs.fontStyle} ${cs.fontWeight} ${cs.fontSize} ${cs.fontFamily}`;
      const text = (sel.selectedOptions[0]?.textContent ?? '').trim();
      const need = measure.measureText(text).width;
      const room = sel.clientWidth - parseFloat(cs.paddingLeft) - parseFloat(cs.paddingRight);
      if (need > room + 1)
        problems.push(`${describe(el)} corta su opción «${text}»: necesita ${Math.round(need)} px y tiene ${Math.round(room)} px.`);
    });

    if (W <= TOUCH_MAX) {
      doc.querySelectorAll(controls).forEach((el) => {
        if (foreign(el) || !shown(el) || inert(el)) return;
        if (el.tagName === 'A' && (el.closest('p, .lesson-markdown') || inlineLink(el))) return; // inline link in running text
        const r = touchBox(el);
        if (r.height < 43.5 || r.width < 43.5) problems.push(`${describe(el)} mide ${Math.round(r.width)}×${Math.round(r.height)} px (mínimo 44×44).`);
      });
    }

    const main = doc.querySelector('main.app-shell__main');
    doc.querySelectorAll('.k-pagebar').forEach((bar) => {
      const b = bar.getBoundingClientRect();
      bar.querySelectorAll('*').forEach((el) => {
        if (!shown(el) || foreign(el)) return;
        const r = el.getBoundingClientRect();
        if (r.bottom > b.bottom + 1 || r.top < b.top - 1)
          problems.push(`${describe(el)} se sale de la barra de la página: y=${Math.round(r.top)}…${Math.round(r.bottom)}, barra y=${Math.round(b.top)}…${Math.round(b.bottom)}.`);
      });
      if (main) {
        const m = main.getBoundingClientRect();
        if (Math.abs(b.left - m.left) > 1 || Math.abs(b.right - m.right) > 1)
          problems.push(`La barra de la página no llega a los bordes de main: barra x=${Math.round(b.left)}…${Math.round(b.right)}, main x=${Math.round(m.left)}…${Math.round(m.right)}.`);
      }
    });

    const articles = doc.querySelectorAll('article').length;
    if (articles > 0) problems.push(`Hay ${articles} <article>: blazor.bootstrap.css les pone relleno con !important desde 641 px; usar <section> o <div>.`);

    return [...new Set(problems)];
  });
}
