// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Microsoft.AspNetCore.SignalR;
using MatPlotLibNet.Models;
using MatPlotLibNet.Rendering.Svg;
using MatPlotLibNet.Serialization;

namespace MatPlotLibNet.AspNetCore;

/// <summary>Default <see cref="IChartPublisher"/> implementation that broadcasts chart updates via a SignalR hub.</summary>
/// <remarks>Made with the hub's <see cref="ChartSubscriptions"/> (as the container makes it), it sends each viewer only what
/// it does not hold yet: a viewer that subscribed with <see cref="ChartHub.SubscribeToParts"/> gets the whole document once,
/// every drawn part in a named group, and after that only the parts that changed (<see cref="IChartHubClient.UpdateChartParts"/>);
/// a viewer that subscribed the old way gets the plain document whenever something changed; and when nothing changed nobody is
/// sent anything, except a viewer that joined since and has no picture yet. That needs a writer that draws the document in its
/// parts, which only the library's own SVG writer does; with any other <see cref="ISvgRenderer"/>, or made without the
/// subscriptions, every publish sends the plain document to the chart's group, as before.
/// <para>Each viewer is sent in its own turn, and a publish returns once its picture is handed to every viewer, before any of them
/// was sent it: a viewer whose network stopped holds up nobody, neither the other viewers nor the next publish. A viewer that falls
/// behind is sent the newest picture when its turn comes, not every one it missed, and who moved the view after that picture, never
/// before it. The picture is drawn once per publish, in the publish, whoever views it.</para>
/// <para>What is kept of the pictures sent is kept per viewer, while it views the chart: a publish nobody views keeps nothing, a
/// viewer that leaves takes what was kept for it along, and when the chart ends (<see cref="FigureRegistry.UnregisterAsync"/>)
/// its viewers are let go of what they hold, so the next publish of the chart sends every viewer the whole picture. A viewer is one
/// join, so one that left and came back holds nothing of what was sent before and is sent the whole picture again.</para></remarks>
public sealed class ChartPublisher : IChartPublisher, IKeepingChartPublisher
{
    private readonly IHubContext<ChartHub, IChartHubClient> _hubContext;
    private readonly IChartSerializer _serializer;
    private readonly ISvgRenderer _svgRenderer;
    private readonly ChartSubscriptions? _subscriptions;

    /// <summary>A publisher that sends the plain document to the chart's group on every publish.</summary>
    public ChartPublisher(IHubContext<ChartHub, IChartHubClient> hubContext, IChartSerializer serializer, ISvgRenderer svgRenderer)
    {
        _hubContext = hubContext;
        _serializer = serializer;
        _svgRenderer = svgRenderer;
    }

    /// <summary>A publisher that sends each viewer only what changed, reading who views a chart, and how, from
    /// <paramref name="subscriptions"/>.</summary>
    public ChartPublisher(IHubContext<ChartHub, IChartHubClient> hubContext, IChartSerializer serializer, ISvgRenderer svgRenderer,
        ChartSubscriptions subscriptions) : this(hubContext, serializer, svgRenderer) => _subscriptions = subscriptions;

    /// <inheritdoc />
    public async Task PublishAsync(string chartId, Figure figure, CancellationToken ct = default)
    {
        var json = _serializer.ToJson(figure);
        await _hubContext.Clients.Group(chartId).UpdateChart(chartId, json);
    }

    /// <inheritdoc />
    public async Task PublishSvgAsync(string chartId, Figure figure, CancellationToken ct = default) =>
        _ = await PublishCoreAsync(chartId, figure, ct);

    /// <summary>Publishes as <see cref="PublishSvgAsync"/> does and hands back the plain SVG of the draw, written from the document
    /// that was published (one copy, no second draw).</summary>
    async Task<string?> IKeepingChartPublisher.PublishSvgAndHandOnAsync(string chartId, Figure figure, CancellationToken ct) =>
        (await PublishCoreAsync(chartId, figure, ct)).Plain();

    /// <summary>The one publish of an SVG: drawn once, handed to whoever views it.</summary>
    private async Task<PublishedSvg> PublishCoreAsync(string chartId, Figure figure, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        // A writer that draws no document in parts (any but the library's own) says so itself; its document goes whole. The
        // picture is the chart's, so its ids are made of the chart id: a figure built anew for every publish is the same picture.
        if (_subscriptions is null || _svgRenderer.RenderDocument(figure, chartId) is not { } document)
        {
            string plain = _svgRenderer.Render(figure);
            await _hubContext.Clients.Group(chartId).UpdateChartSvg(chartId, plain);
            return new PublishedSvg(plain, null);
        }

        var picture = new ChartPicture(chartId, document);
        await ToViewersAsync(chartId, viewer => viewer.Show(picture, _hubContext.Clients), group => group.UpdateChartSvg(chartId, picture.Plain));
        return new PublishedSvg(null, picture);
    }

    /// <summary>Lets go of the pictures the viewers of <paramref name="chartId"/> hold, so the next publish sends each of them the
    /// whole picture.</summary>
    Task IKeepingChartPublisher.ForgetAsync(string chartId)
    {
        foreach (var viewer in _subscriptions?.ViewersOf(chartId) ?? []) viewer.Slot.Forget();
        return Task.CompletedTask;
    }

    /// <summary>What a publish drew: the plain SVG when it was written, or the picture it was drawn as, which writes it when asked.</summary>
    private readonly record struct PublishedSvg(string? Written, ChartPicture? Picture)
    {
        /// <summary>The plain SVG of the draw.</summary>
        internal string Plain() => Written ?? Picture!.Plain;
    }

    /// <summary>The one way a message of the chart reaches its viewers: each recorded viewer in its own turn, and the publish does not
    /// wait for any of them. A chart nobody is recorded as viewing (or a publisher made without the subscriptions) still sends to the
    /// chart's group, as it always did: whoever joined it some other way keeps getting it.</summary>
    /// <param name="chartId">The chart.</param>
    /// <param name="toViewer">Hands the message to one viewer.</param>
    /// <param name="toGroup">Sends the message to the chart's group.</param>
    private Task ToViewersAsync(string chartId, Action<ChartViewer> toViewer, Func<IChartHubClient, Task> toGroup)
    {
        var viewers = _subscriptions?.ViewersOf(chartId) ?? [];
        if (viewers.Count == 0) return toGroup(_hubContext.Clients.Group(chartId));
        foreach (var viewer in viewers) toViewer(viewer);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    /// <remarks>Each viewer is told in its own turn, after the picture it was handed before it.</remarks>
    public Task PublishViewChangeAsync(string chartId, string viewerId, string viewerName, CancellationToken ct = default)
    {
        Func<IChartHubClient, Task> moved = client => client.ViewChanged(chartId, viewerId, viewerName);
        return ToViewersAsync(chartId, viewer => viewer.Tell(ViewerMessageKey.ViewChange, _hubContext.Clients, moved), moved);
    }
}
