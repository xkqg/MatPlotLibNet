// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Models;

namespace MatPlotLibNet.AspNetCore;

/// <summary>The publisher behind a publisher that sends charts elsewhere when no SignalR is added: it sends nothing, so the GraphQL
/// publisher in front of it is the only one that does.</summary>
internal sealed class NullChartPublisher : IChartPublisher
{
    /// <summary>The one instance; it holds no state.</summary>
    internal static readonly NullChartPublisher Instance = new();

    /// <inheritdoc />
    public Task PublishAsync(string chartId, Figure figure, CancellationToken ct = default) => Task.CompletedTask;

    /// <inheritdoc />
    public Task PublishSvgAsync(string chartId, Figure figure, CancellationToken ct = default) => Task.CompletedTask;
}
