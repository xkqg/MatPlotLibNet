// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Microsoft.AspNetCore.SignalR;

namespace MatPlotLibNet.AspNetCore;

/// <summary>Default <see cref="ICallerPublisher"/> implementation that sends a tooltip to the one connection that hovered,
/// never to the chart's group.</summary>
/// <remarks>Made with the hub's <see cref="ChartSubscriptions"/> (as the container makes it), the tooltip is handed to that
/// viewer's own turn of sends and the call returns at once: a viewer whose network stopped does not hold up the chart's session,
/// and is sent its latest tooltip, not every one it asked for meanwhile. A connection that is not a viewer of the chart is sent
/// nothing, as its pointer is relayed to nobody. Made without the subscriptions, it sends to the connection itself.</remarks>
public sealed class CallerPublisher : ICallerPublisher
{
    private readonly IHubContext<ChartHub, IChartHubClient> _hubContext;
    private readonly ChartSubscriptions? _subscriptions;

    /// <summary>A publisher that sends each tooltip to the connection itself.</summary>
    /// <param name="hubContext">The hub the tooltip is sent through.</param>
    public CallerPublisher(IHubContext<ChartHub, IChartHubClient> hubContext) => _hubContext = hubContext;

    /// <summary>A publisher that hands each tooltip to the turn of sends of the viewer that hovered.</summary>
    /// <param name="hubContext">The hub the tooltip is sent through.</param>
    /// <param name="subscriptions">Who views which chart, each viewer with its turn of sends.</param>
    internal CallerPublisher(IHubContext<ChartHub, IChartHubClient> hubContext, ChartSubscriptions subscriptions)
        : this(hubContext) => _subscriptions = subscriptions;

    /// <inheritdoc />
    public Task SendTooltipAsync(string connectionId, string chartId, string html, CancellationToken ct = default)
    {
        Func<IChartHubClient, Task> tooltip = client => client.ReceiveTooltipContent(chartId, html);
        if (_subscriptions is null) return tooltip(_hubContext.Clients.Client(connectionId));
        _subscriptions.ViewerOf(chartId, connectionId)?.Tell(ViewerMessageKey.Tooltip, _hubContext.Clients, tooltip);
        return Task.CompletedTask;
    }
}
