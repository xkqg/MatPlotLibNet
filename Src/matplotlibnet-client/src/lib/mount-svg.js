// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

// The one way a page puts a chart's SVG in place: the npm packages import this file, and the ASP.NET Core package serves the very
// same file next to the chart hub (MapChartHub, at {hub}/mount-svg.js) for a page that imports it from there. It is plain JavaScript
// so that both read one file.

/**
 * The connection the script inside a chart reaches the server through: a SignalR `HubConnection`, or anything with its `invoke`
 * and `on`.
 * @typedef {{ invoke(method: string, ...args: unknown[]): unknown, on(name: string, handler: (...args: any[]) => void): void }} MplHub
 */

/**
 * Mounts a chart's SVG markup in `host` and runs the scripts inside it.
 *
 * The interaction script of a chart travels inside the SVG, and a browser never runs a `<script>` that arrives through
 * `innerHTML`; each one is replaced by a fresh copy, which the browser runs as it is inserted. The host also becomes the home of
 * `hub`: the script looks for its connection on the host of its own chart (`data-mpl-live`) before it looks at a page global, so
 * two live charts on a page cannot reach for the same one.
 *
 * A chart the viewer is in the middle of a drag or a band on says so (`data-mpl-busy`). Replacing it would cut the gesture off,
 * so the latest markup waits for the chart's `mpl:idle` event and is mounted then.
 *
 * @param {HTMLElement} host The element the chart stands in.
 * @param {string} svgMarkup The chart's SVG.
 * @param {MplHub} [hub] The connection the chart's script sends its gestures through.
 * @returns {void}
 */
export function mountSvg(host, svgMarkup, hub) {
  /** @type {any} */
  const live = host;

  const busy = live.querySelector('svg[data-mpl-busy]');
  if (busy) {
    const first = !live.__mplHeldBack;
    live.__mplHeldBack = svgMarkup;
    if (first) {
      busy.addEventListener('mpl:idle', () => {
        const held = live.__mplHeldBack;
        live.__mplHeldBack = null;
        if (held) mountSvg(host, held, hub);
      }, { once: true });
    }
    return;
  }

  if (hub) {
    live.__mplHub = hub;
    live.setAttribute('data-mpl-live', '');
  }

  live.innerHTML = svgMarkup;
  live.querySelectorAll('script').forEach((/** @type {Element} */ inert) => {
    const fresh = document.createElementNS(inert.namespaceURI, 'script');
    for (const attr of Array.from(inert.attributes)) fresh.setAttribute(attr.name, attr.value);
    fresh.textContent = inert.textContent;
    inert.parentNode.replaceChild(fresh, inert);
  });
}
