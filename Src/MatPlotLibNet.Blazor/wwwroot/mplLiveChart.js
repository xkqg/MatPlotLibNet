// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

// The page side of MplLiveChart. The server-interactive scripts inside a chart's SVG reach the server through
// a hub connection they find on the chart's host element (host.__mplHub); here that connection is a proxy whose
// invoke() goes through the component to the one SignalR connection the .NET client holds, and whose on()
// collects the handlers the script registers for the messages the server sends about the other viewers. A picture is
// mounted with the one mount module every host uses (mount-svg.js, the npm client's file, which the chart hub serves next to
// itself), which runs its scripts and holds a redraw back while the viewer is in the middle of a gesture.

// Makes the host element the home of the proxy, and loads the mount module from where the chart hub serves it.
export async function attach(host, bridge, mountModuleUrl) {
    host.__mplMountSvg = (await import(mountModuleUrl)).mountSvg;
    const handlers = {};
    host.__mplHandlers = handlers;
    host.__mplHub = {
        // A rejected send (a connection that is down, a circuit that is closing) must not surface in the page.
        invoke: (method, payload) => bridge.invokeMethodAsync('Send', method, payload).catch(() => { }),
        on: (name, fn) => { (handlers[name] || (handlers[name] = [])).push(fn); }
    };
}

// Passes a message the server sent to the handlers the scripts of this chart registered for it.
export function deliver(host, method, args) {
    const list = host.__mplHandlers && host.__mplHandlers[method];
    if (!list) return;
    for (const fn of list.slice()) fn.apply(null, args);
}

// Mounts a picture of the chart where the component keeps it, with the connection the chart's script sends through.
export function mount(host, svg) {
    host.__mplMountSvg(host.querySelector('[data-mpl-mount]') || host, svg, host.__mplHub);
}
