// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace MatPlotLibNet.Rendering.Svg;

/// <summary>The pieces of code every embedded script shares, each written once and put into the scripts that need it: how a
/// script finds the chart it belongs to, how it holds a pointer for a drag, how it turns a pointer into the chart's own units and
/// how it reads a token of the interaction theme off the chart. Every script is an immediately run function of its own, so a
/// piece is part of each script that uses it; each line carries the indent of the script's body, and a piece is put on a line of
/// its own.</summary>
internal static class SvgScriptPreamble
{
    /// <summary>The chart of the script: the parent of the script that is running, so two charts on one page each wire their own.
    /// A host that runs the script itself leaves no current script; the chart is then the one chart on the page that holds a
    /// script, and with two or more nothing is wired, since any guess would wire one chart twice and leave another unwired. A
    /// script that found no chart does nothing.</summary>
    internal const string Root =
        "    var svg = (document.currentScript && document.currentScript.parentNode) || (function () {\n" +
        "        var own = null, scripts = document.querySelectorAll('svg > script');\n" +
        "        for (var i = 0; i < scripts.length; i++) { if (own && scripts[i].parentNode !== own) return null; own = scripts[i].parentNode; }\n" +
        "        return own;\n" +
        "    })();\n" +
        "    if (!svg || svg.tagName !== 'svg') return;";

    /// <summary>The plot an element of the chart belongs to: the part of a subplot it stands in (a scripted chart is written in its
    /// parts, <see cref="SvgFigureDocument.ToSvg"/>), else the whole chart for what belongs to no subplot (a figure legend). Every
    /// plot numbers its series and legend entries from nought, so a script looks a number up inside the plot, never in the chart.
    /// <c>axesIndexOf</c> is that plot's index, or minus one for the whole chart.</summary>
    internal static readonly string AxesScope =
        "        function axesOf(el) { var part = el.closest ? el.closest('[" + SvgPartMarker.Attribute + "]') : null; " +
        "return part && part.getAttribute('" + SvgPartMarker.Attribute + "').indexOf('" + SvgFigureDocument.AxesPartPrefix + "') === 0 ? part : svg; }\n" +
        "        function axesIndexOf(el) { var part = axesOf(el); " +
        "return part === svg ? -1 : parseInt(part.getAttribute('" + SvgPartMarker.Attribute + "').slice(" + SvgFigureDocument.AxesPartPrefix.Length.InvariantText() + "), 10); }";

    /// <summary>The series an element of the chart belongs to: the group of its series, else the whole chart. A series numbers what
    /// it draws by its own count (a treemap's nodes from "0", a Sankey diagram's by index), so a script builds its tables once per
    /// series, never over the chart.</summary>
    internal const string SeriesScope =
        "        function seriesOf(el) { return (el.closest && el.closest('[" + SvgAttributes.SeriesIndex + "]')) || svg; }\n" +
        "        function seriesIn(selector) { var found = []; svg.querySelectorAll(selector).forEach(function (el) { var s = seriesOf(el); if (found.indexOf(s) < 0) found.push(s); }); return found; }";

    /// <summary>Whether the chart is still on the page, and what it leaves on the page outside itself, owned by it. A host may put a
    /// redrawn chart in place of the old one and run its scripts again, so a script ties what outlives the chart to the chart:
    /// <c>gone()</c> says the chart was taken off the page; <c>overlay(kind)</c> is the one element of that kind the chart puts on
    /// the page (a tooltip), and an overlay whose chart is gone is removed whenever a script with this piece runs;
    /// <c>route(hub, method, id, handler)</c> hands a message of the page's hub connection for the chart <c>id</c> to every chart of
    /// that id still on the page, with one handler on the connection per message, so the same chart shown twice hears it twice and
    /// a chart that is gone hears nothing. A timer stops itself when <c>gone()</c>.</summary>
    internal const string Lifetime = """
            function gone() { return !svg.isConnected; }
            function sweep() {
                var all = document.querySelectorAll('[data-mpl-overlay]');
                for (var i = 0; i < all.length; i++) {
                    var owner = all[i].__mplChart;
                    if (owner && !owner.isConnected && all[i].parentNode) all[i].parentNode.removeChild(all[i]);
                }
            }
            function overlay(kind) {
                sweep();
                var all = document.querySelectorAll('[data-mpl-overlay]');
                for (var i = 0; i < all.length; i++) if (all[i].__mplChart === svg && all[i].getAttribute('data-mpl-overlay') === kind) return all[i];
                var el = document.createElement('div');
                el.setAttribute('data-mpl-overlay', kind);
                el.__mplChart = svg;
                document.body.appendChild(el);
                return el;
            }
            function route(hub, method, id, handler) {
                var tables = hub.__mplRoutes || (hub.__mplRoutes = {});
                var routes = tables[method];
                if (!routes) {
                    routes = tables[method] = {};
                    hub.on(method, function (to) {
                        var args = Array.prototype.slice.call(arguments, 1);
                        var live = (routes[to] || []).filter(function (r) { return !r.gone(); });
                        routes[to] = live;
                        live.forEach(function (r) { r.handler.apply(null, args); });
                    });
                }
                (routes[id] = routes[id] || []).push({ gone: gone, handler: handler });
            }
            sweep();
        """;

    /// <summary>Says a brush ended, from one corner to the other in the chart's own units: <c>mpl:selection</c> on the chart, which
    /// the row selection of a linked chart reads. The brush of a chart and the brush of a chart whose gestures go to a server both
    /// say it here, so a linked chart is told whichever brushed.</summary>
    internal const string Brushed = """
            function brushed(p0, p1) {
                svg.dispatchEvent(new CustomEvent('mpl:selection', { detail: {
                    x1: Math.min(p0.x, p1.x), y1: Math.min(p0.y, p1.y),
                    x2: Math.max(p0.x, p1.x), y2: Math.max(p0.y, p1.y)
                }, bubbles: true }));
            }
        """;

    /// <summary>Holds a pointer to an element for a drag: a pointer the browser does not know (a synthetic event, a mouse event
    /// without a pointer) is left alone, and a refusal never stops the drag.</summary>
    internal const string Capture = """
            function capture(el, e) { if (el.setPointerCapture && e.pointerId !== undefined) try { el.setPointerCapture(e.pointerId); } catch (_) {} }
        """;

    /// <summary>Lets a held pointer go, under the same guard as <see cref="Capture"/>; only a script that lets go itself carries it.</summary>
    internal const string Release = """
            function release(el, e) { if (el.releasePointerCapture && e.pointerId !== undefined) try { el.releasePointerCapture(e.pointerId); } catch (_) {} }
        """;

    /// <summary>A token of the interaction theme off the chart's root (<see cref="Transforms.SvgTransform.InteractionToken.Read"/>): the number the root
    /// carries, else the default the script was written with. A token of nought is a token, not a missing one.</summary>
    internal const string Token = """
            function token(name, dflt) { var v = parseFloat(svg.getAttribute(name)); return isNaN(v) ? dflt : v; }
        """;

    /// <summary>Whether the page's reader asked for reduced motion (<c>prefers-reduced-motion</c>): a script that animates then
    /// does not.</summary>
    internal const string ReducedMotion = """
            var reduceMotion = !!(window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches);
        """;

    /// <summary>What one notch of the wheel scales a range by when it zooms in (<see cref="Interaction.ZoomNotch.In"/>), as a
    /// script writes it; a notch out is its power of minus one.</summary>
    internal static readonly string ZoomNotchIn = Interaction.ZoomNotch.In.InvariantText("R");

    /// <summary>A point of the page (client pixels) in the chart's own units, through the chart's screen transform; a chart that
    /// is not laid out has none, and the point is then read against its box.</summary>
    internal const string UserPoint = """
            function userPoint(x, y) {
                var m = svg.getScreenCTM ? svg.getScreenCTM() : null;
                if (!m) { var r = svg.getBoundingClientRect(); return { x: x - r.left, y: y - r.top }; }
                var pt = svg.createSVGPoint(); pt.x = x; pt.y = y;
                return pt.matrixTransform(m.inverse());
            }
        """;
}
