// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Rendering.Svg;
using MatPlotLibNet.Rendering;

namespace MatPlotLibNet.Transforms;

public sealed partial class SvgTransform
{
    // What the comments of the script below said. They are not emitted: a figure that carries the script carries no
    // comment of it. Each note stands at the line it was written beside.
    // at `svg.querySelectorAll('g.legend').forEach(function (legend, place) {`
    //   Every plot draws a legend of its own, so each legend is wired to its own entries, with a state and a
    //   remembered offset of its own: a drag on an entry moves the legend the entry is in.
    // at `var dx = 0, dy = 0;`
    //   Shared drag state across the listeners of one legend — only one finger drags at a time.
    //   current accumulated translate
    // at `var host = svg.parentNode;`
    //   The drop must SURVIVE a server re-render. A live chart replaces its whole SVG on every
    //   push, so a transform set only on this SVG would live exactly until the next frame and the
    //   legend would snap back under the reader's hand. The offset is therefore parked on the
    //   HOST element — the container the SVG is swapped inside, which outlives the swap — and read
    //   back the moment a new SVG's script runs. Per-chart by construction: each live chart has its
    //   own host, so two charts on one page cannot inherit each other's position.
    // at `var MEM = 'data-mpl-legend-offset-' + place + (chartId ? '-' + chartId : '');`
    //   Keyed by the legend's place in the chart, and by the chart's id when it has one: a host can hold more
    //   than one chart, and two legends may never inherit each other's position. An svg carries no id of its
    //   own to key it by.
    // at `var startX = 0, startY = 0;`
    //   pointer at mousedown
    // at `var startDx = 0, startDy = 0;`
    //   translate at mousedown
    // at `var THRESH2 = 25;`
    //   5-px²
    // at `function clampDelta(nx, ny) {`
    //   Clamp dx/dy so a runaway drag can't park the legend
    //   off-canvas where the user can't get it back. Uses the legend's resting bbox
    //   (real browser via getBBox) to keep at least 20% of the legend inside the
    //   viewBox; falls back to a coarse |dx|<=vbWidth, |dy|<=vbHeight cap when
    //   getBBox is unavailable (an environment without a layout engine).
    // at `var slack = 0.2;`
    //   require at least 20% of legend inside chart
    // at `if (nx > vbW) nx = vbW; else if (nx < -vbW) nx = -vbW;`
    //   Coarse cap (no getBBox): can't translate more than one
    //   viewBox-dimension in either direction.
    // at `var items = legend.querySelectorAll('[{{SvgAttributes.LegendIndex}}]');`
    //   Per-item closures (some embedding environments don't bind `this` to the element
    //   on listener invocation, so we capture `item` from the forEach closure instead).
    // at `item.style.userSelect = 'none';`
    //   Suppress native text-selection during drag — without this the browser
    //   interprets the drag as a select-text gesture and the legend label gets
    //   visually highlighted while the user is moving the legend.
    // at `e.preventDefault();`
    //   belt-and-braces: also blocks text-selection start
    // at `e.stopPropagation();`
    //   Prevent the pan/zoom script's bubble-phase pointerdown listener from
    //   also calling svg.setPointerCapture(e.pointerId) — last-call-wins on
    //   pointer capture would otherwise redirect every subsequent pointermove
    //   and the synthetic click to the SVG root, never reaching the legend
    //   item and breaking both drag tracking and the click-to-toggle handoff.
    // at `if (!isDown) return;`
    //   hover does NOT poison
    // at `e.stopPropagation();`
    //   suppress pan/zoom while dragging legend
    // at `remember();`
    //   the drop outlives this SVG
    // at `var swallow = function(ev) {`
    //   Suppress the synthetic click that the browser fires after pointerup —
    //   otherwise the toggle handler would hide the series at drag-drop.
    // at `restore();`
    //   a freshly pushed SVG picks the legend up where the reader left it
    /// <summary>Embedded JavaScript that lets the user drag the legend group to any position on the
    /// chart. Press-and-hold any legend item, drag the cursor, release to drop. The translation is
    /// applied client-side as a <c>transform="translate(dx,dy)"</c> attribute on the parent
    /// <c>&lt;g class="legend"&gt;</c>; it is NOT persisted across server-side re-renders.</summary>
    /// <remarks>
    /// <para>Coexists with <see cref="Transforms.SvgTransform.LegendToggleScript"/> via DOM-level
    /// coordination, not shared state:</para>
    /// <list type="bullet">
    ///   <item><description><b>Toggle vs drag</b>: pointerdown does NOT toggle (the toggle script acts
    ///     on click only). Drag tracks pointer movement; once it crosses the 5-px² threshold, the synthetic
    ///     click that follows pointerup gets suppressed via a one-shot capture-phase
    ///     <c>stopPropagation</c> listener. Click without drag falls through to toggle.</description></item>
    ///   <item><description><b>Pan/zoom vs drag</b>: drag listeners run in capture phase on the legend
    ///     items themselves; once a drag is engaged we <c>stopPropagation</c> on each pointermove so
    ///     the SVG-root pan handler cannot also pan the chart while the user is repositioning the
    ///     legend.</description></item>
    ///   <item><description><b>Hover vs drag</b>: the pointermove handler bails when
    ///     <c>isDown</c> is false, so hovering a legend item does not latch any state.</description></item>
    ///   <item><description><b>Pointer capture</b>: <c>setPointerCapture</c> is wrapped in try/catch
    ///     and called on the item that received pointerdown — keeps subsequent pointermove/pointerup
    ///     events targeted at that item even if the cursor leaves the legend's bbox during the
    ///     drag.</description></item>
    /// </list>
    /// <para><b>Harness gap</b>: the script test harness does not honour capture-phase
    /// ordering, so the drag-suppresses-click behaviour cannot be pinned in a unit test; it
    /// needs a real browser to check. The unit-testable behaviours — translate-on-drag,
    /// threshold, hover-no-poison, accumulate-across-drops — are covered by unit tests.</para>
    /// <para>The script that lets a legend be dragged and toggles a series from its entry, as markup to put in the SVG.</para>
    /// </remarks>
    internal static string LegendDragScript => $$"""
        <script type="text/ecmascript"><![CDATA[
        (function() {
            'use strict';
        {{SvgScriptPreamble.Root}}
        {{SvgScriptPreamble.Capture}}
            var chartId = svg.getAttribute('{{SvgAttributes.ChartId}}');
            svg.querySelectorAll('g.legend').forEach(function (legend, place) {
                var dx = 0, dy = 0;

                var host = svg.parentNode;
                var MEM = 'data-mpl-legend-offset-' + place + (chartId ? '-' + chartId : '');
                function remember() {
                    if (host && host.setAttribute) try { host.setAttribute(MEM, dx + ',' + dy); } catch (_) {}
                }
                function restore() {
                    if (!host || !host.getAttribute) return;
                    var saved = null;
                    try { saved = host.getAttribute(MEM); } catch (_) {}
                    if (!saved) return;
                    var parts = String(saved).split(',');
                    var sx = parseFloat(parts[0]), sy = parseFloat(parts[1]);
                    if (isNaN(sx) || isNaN(sy) || (sx === 0 && sy === 0)) return;
                    dx = sx; dy = sy;
                    setTransform();
                }
                var startX = 0, startY = 0;
                var startDx = 0, startDy = 0;
                var isDown = false, dragged = false;
                var THRESH2 = 25;

                function setTransform() {
                    legend.setAttribute('transform', 'translate(' + dx + ',' + dy + ')');
                }

                function clampDelta(nx, ny) {
                    var vbAttr = svg.getAttribute('viewBox') || '';
                    var vb = vbAttr.split(' ').map(Number);
                    if (vb.length < 4) return [nx, ny];
                    var vbX = vb[0], vbY = vb[1], vbW = vb[2], vbH = vb[3];
                    var bb = null;
                    if (legend.getBBox) try { bb = legend.getBBox(); } catch (_) {}
                    if (bb && bb.width > 0 && bb.height > 0) {
                        var slack = 0.2;
                        var minDx = vbX - (bb.x + bb.width  * (1 - slack));
                        var maxDx = vbX + vbW - (bb.x + bb.width  * slack);
                        var minDy = vbY - (bb.y + bb.height * (1 - slack));
                        var maxDy = vbY + vbH - (bb.y + bb.height * slack);
                        if (nx < minDx) nx = minDx; else if (nx > maxDx) nx = maxDx;
                        if (ny < minDy) ny = minDy; else if (ny > maxDy) ny = maxDy;
                    } else {
                        if (nx > vbW) nx = vbW; else if (nx < -vbW) nx = -vbW;
                        if (ny > vbH) ny = vbH; else if (ny < -vbH) ny = -vbH;
                    }
                    return [nx, ny];
                }

                var items = legend.querySelectorAll('[{{SvgAttributes.LegendIndex}}]');
                items.forEach(function(item) {
                    item.style.cursor = 'grab';
                    item.style.userSelect = 'none';
                    item.style.webkitUserSelect = 'none';
                    item.addEventListener('pointerdown', function(e) {
                        isDown = true; dragged = false;
                        startX = e.clientX; startY = e.clientY;
                        startDx = dx; startDy = dy;
                        capture(item, e);
                        legend.style.cursor = 'grabbing';
                        e.preventDefault();
                        e.stopPropagation();
                    }, true);
                    item.addEventListener('pointermove', function(e) {
                        if (!isDown) return;
                        var ddx = e.clientX - startX, ddy = e.clientY - startY;
                        if (!dragged && ddx*ddx + ddy*ddy > THRESH2) dragged = true;
                        if (dragged) {
                            var clamped = clampDelta(startDx + ddx, startDy + ddy);
                            dx = clamped[0]; dy = clamped[1];
                            setTransform();
                            e.stopPropagation();
                        }
                    }, true);
                    item.addEventListener('pointerup', function(e) {
                        if (!isDown) return;
                        isDown = false;
                        legend.style.cursor = 'grab';
                        if (dragged) {
                            remember();
                            var swallow = function(ev) {
                                ev.stopPropagation();
                                item.removeEventListener('click', swallow, true);
                            };
                            item.addEventListener('click', swallow, true);
                        }
                    }, true);
                    item.addEventListener('pointercancel', function() {
                        if (isDown) { isDown = false; legend.style.cursor = 'grab'; }
                    }, true);
                });

                restore();
            });
        })();
        ]]></script>
        """;
}
