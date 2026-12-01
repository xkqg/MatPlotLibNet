// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using MatPlotLibNet.Models;
using MatPlotLibNet.Rendering.Svg;

namespace MatPlotLibNet.AspNetCore;

/// <summary>One picture a publish drew of a chart, and what a viewer is sent of it. The document is drawn once, by the publish; what
/// a viewer is sent is written from it when that viewer's turn comes (<see cref="ViewerSendSlot"/>), and each piece at most once for
/// the picture however many viewers are sent it: the plain SVG, the wrapped SVG (every drawn part in a named group), and the parts
/// that changed since a picture a viewer holds, once for each picture held.</summary>
/// <remarks>A picture is numbered by the one clock of changes (<see cref="ChangeClock"/>): of two publishes of a chart the later one
/// carries the later number, whatever order their pictures reach a viewer in, so every viewer is left with the same newest one.</remarks>
internal sealed class ChartPicture
{
    private readonly Lazy<string> _plain;
    private readonly Lazy<string> _wrapped;

    // Keyed by the number of the picture held, never by the picture itself: a picture keeps none of the pictures before it alive.
    private readonly ConcurrentDictionary<long, ChartSvgParts?> _partsSince = new();

    /// <summary>The picture of <paramref name="chartId"/> a publish drew as <paramref name="document"/>, numbered now.</summary>
    /// <param name="chartId">The chart.</param>
    /// <param name="document">The document the publish drew, in its parts.</param>
    internal ChartPicture(string chartId, SvgFigureDocument document)
    {
        ChartId = chartId;
        Document = document;
        Number = ChangeClock.Next();
        _plain = new Lazy<string>(document.ToSvg);
        _wrapped = new Lazy<string>(document.ToWrappedSvg);
    }

    /// <summary>The chart the picture is of.</summary>
    internal string ChartId { get; }

    /// <summary>The document the publish drew.</summary>
    internal SvgFigureDocument Document { get; }

    /// <summary>Later than the number of every picture published before it.</summary>
    internal long Number { get; }

    /// <summary>The plain SVG of the picture, written once.</summary>
    internal string Plain => _plain.Value;

    /// <summary>Sends a viewer what it does not hold of this picture: the whole document when it holds nothing of the chart, or a
    /// picture of another frame (another title, other scripts, another number of subplots); otherwise, when something changed, the
    /// parts that changed to a viewer that patches and the whole plain document to one that does not; and nothing when nothing changed.</summary>
    /// <param name="client">The viewer's connection.</param>
    /// <param name="held">The picture the viewer holds, in the form it is sent now; <see langword="null"/> when it holds none.</param>
    /// <param name="patches">Whether the viewer patches (<see cref="ChartHub.SubscribeToParts"/>).</param>
    /// <returns>The send, or a completed task when the viewer is sent nothing.</returns>
    internal Task SendAsync(IChartHubClient client, ChartPicture? held, bool patches)
    {
        if (held is null || !SameFrame(held.Document, Document)) return client.UpdateChartSvg(ChartId, patches ? _wrapped.Value : Plain);
        if (PartsSince(held) is not { } parts) return Task.CompletedTask;
        return patches ? client.UpdateChartParts(ChartId, parts) : client.UpdateChartSvg(ChartId, Plain);
    }

    /// <summary>The parts of this picture that differ from <paramref name="held"/>, worked out once for each picture held.</summary>
    private ChartSvgParts? PartsSince(ChartPicture held) =>
        _partsSince.GetOrAdd(held.Number, static (_, pair) => PatchOf(pair.Before, pair.Now), (Before: held.Document, Now: Document));

    /// <summary>Whether <paramref name="now"/> has the frame of <paramref name="before"/>: the same title and description, the
    /// same scripts and as many subplots, so a viewer holding <paramref name="before"/> can be brought to <paramref name="now"/>
    /// part by part.</summary>
    private static bool SameFrame(SvgFigureDocument before, SvgFigureDocument now) =>
        before.HeadBody == now.HeadBody && before.Axes.Count == now.Axes.Count && before.Scripts.SequenceEqual(now.Scripts);

    /// <summary>The parts of <paramref name="now"/> that differ from <paramref name="before"/>, or <see langword="null"/> when
    /// none does. A subplot that was handed out again is the same context; one drawn again that came out the same is equal in
    /// its markup; either is left out.</summary>
    private static ChartSvgParts? PatchOf(SvgFigureDocument before, SvgFigureDocument now)
    {
        string? root = before.RootTag == now.RootTag ? null : now.RootTag;
        string? background = SameMarkup(before.Background, now.Background) ? null : now.WrappedBackground();
        string? overlay = SameMarkup(before.Overlay, now.Overlay) ? null : now.WrappedOverlay();
        var axes = new List<ChartSvgAxesPart>();
        for (int i = 0; i < now.Axes.Count; i++)
            if (!SameMarkup(before.Axes[i], now.Axes[i]))
                axes.Add(new ChartSvgAxesPart(i, now.WrappedAxes(i)));

        return root is null && background is null && overlay is null && axes.Count == 0
            ? null
            : new ChartSvgParts(root, background, overlay, axes);
    }

    private static bool SameMarkup(SvgRenderContext before, SvgRenderContext now) =>
        ReferenceEquals(before, now) || before.Markup.Equals(now.Markup);
}
