// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;

namespace MatPlotLibNet.AspNetCore;

/// <summary>Who is looking at which chart. SignalR groups carry no membership count, so a publisher that
/// renders to a group nobody has joined does the work for no one — and a server-rendered wall pays that per
/// frame, per chart. The hub keeps the ledger here; a render lane asks <see cref="HasSubscribers"/> before it
/// spends a frame.</summary>
public interface IChartSubscriptions
{
    /// <summary>Whether at least one connection is subscribed to <paramref name="chartId"/>.</summary>
    bool HasSubscribers(string chartId);

    /// <summary>How many connections are subscribed to <paramref name="chartId"/>.</summary>
    int Count(string chartId);
}

/// <summary>The default ledger: chart → the viewers in it, each the connection it came on, the number it was given when it
/// joined, whether it patches and the slot everything it is sent goes through. A join is one viewer,
/// written in one step, and whoever reads the viewers of a chart reads them in one snapshot, so a publisher never sees half a join.
/// What a viewer is sent lives with its join and goes with it: a chart its last viewer left keeps nothing.
/// <para>The number is what a viewer is called ("Viewer 3"). It follows the order of joining and is never given twice while the
/// chart is viewed: a viewer who leaves and comes back is a new viewer with the next number, so a cursor label cannot later belong
/// to someone else. A chart its last viewer left is let go of, count included, so what the ledger keeps does not grow with every
/// id a client names; a log that has to tell viewers apart over time has the connection id.</para>
/// <para>Changes are made one at a time; reading takes no lock, because the hub reads on every event.</para></summary>
public sealed class ChartSubscriptions : IChartSubscriptions
{
    /// <summary>The viewers of one chart by connection, and the last number given.</summary>
    private sealed class Viewers
    {
        internal readonly ConcurrentDictionary<string, ChartViewer> ByConnection = new(StringComparer.Ordinal);
        internal int Last;
    }

    private readonly ConcurrentDictionary<string, Viewers> _byChart = new(StringComparer.Ordinal);
    private readonly object _changes = new();

    /// <summary>Record that <paramref name="connectionId"/> joined <paramref name="chartId"/>. A connection that is already
    /// in the chart keeps its number.</summary>
    public void Subscribe(string chartId, string connectionId) => Join(chartId, connectionId, patches: false);

    /// <summary>Record that <paramref name="connectionId"/> joined <paramref name="chartId"/> as a viewer that patches: it is
    /// sent the whole document once, every drawn part in a named group, and after that only the parts that changed
    /// (<see cref="IChartHubClient.UpdateChartParts"/>).</summary>
    public void SubscribeToParts(string chartId, string connectionId) => Join(chartId, connectionId, patches: true);

    /// <summary>The one way a connection joins a chart: a new viewer with the next number, or the one already there, keeping its
    /// number and patching from now on when it asks to.</summary>
    private void Join(string chartId, string connectionId, bool patches)
    {
        lock (_changes)
        {
            var viewers = _byChart.GetOrAdd(chartId, static _ => new Viewers());
            viewers.ByConnection[connectionId] = viewers.ByConnection.TryGetValue(connectionId, out var there)
                ? there with { Patches = there.Patches || patches }
                : new ChartViewer(connectionId, ++viewers.Last, patches, new ViewerSendSlot());
        }
    }

    /// <summary>Every viewer of <paramref name="chartId"/>, in one snapshot.</summary>
    internal IReadOnlyList<ChartViewer> ViewersOf(string chartId) =>
        _byChart.TryGetValue(chartId, out var viewers) ? [.. viewers.ByConnection.Values] : [];

    /// <summary>The viewer <paramref name="connectionId"/> is in <paramref name="chartId"/>, or <see langword="null"/> when the
    /// connection is not in it.</summary>
    internal ChartViewer? ViewerOf(string chartId, string connectionId) =>
        _byChart.TryGetValue(chartId, out var viewers) && viewers.ByConnection.TryGetValue(connectionId, out var viewer) ? viewer : null;

    /// <summary>Every viewer of <paramref name="chartId"/> but the one on <paramref name="connectionId"/>, in one snapshot.</summary>
    internal IEnumerable<ChartViewer> OthersOf(string chartId, string connectionId) =>
        ViewersOf(chartId).Where(viewer => !string.Equals(viewer.ConnectionId, connectionId, StringComparison.Ordinal));

    /// <summary>Every connection in <paramref name="chartId"/>, the ones that patch included.</summary>
    /// <param name="chartId">The chart.</param>
    public IReadOnlyList<string> ConnectionsOf(string chartId) => [.. ViewersOf(chartId).Select(viewer => viewer.ConnectionId)];

    /// <summary>The connections in <paramref name="chartId"/> that patch (<see cref="SubscribeToParts"/>).</summary>
    /// <param name="chartId">The chart.</param>
    public IReadOnlyList<string> PartsConnectionsOf(string chartId) =>
        [.. ViewersOf(chartId).Where(viewer => viewer.Patches).Select(viewer => viewer.ConnectionId)];

    /// <summary>Record that <paramref name="connectionId"/> left <paramref name="chartId"/>.</summary>
    public void Unsubscribe(string chartId, string connectionId)
    {
        lock (_changes) Leave(chartId, connectionId);
    }

    /// <summary>A connection went away: it leaves every chart it joined. A browser that closes never calls
    /// Unsubscribe, and a lane must not keep rendering for a tab that is gone.</summary>
    public void Disconnected(string connectionId)
    {
        lock (_changes)
            foreach (string chartId in ChartsOf(connectionId))
                Leave(chartId, connectionId);
    }

    /// <summary>The one way a connection leaves a chart; the chart is let go of with its last viewer.</summary>
    private void Leave(string chartId, string connectionId)
    {
        if (_byChart.TryGetValue(chartId, out var viewers) && viewers.ByConnection.TryRemove(connectionId, out _) && viewers.ByConnection.IsEmpty)
            _byChart.TryRemove(chartId, out _);
    }

    /// <summary>The charts a connection is in, so the others in each can be told when it leaves.</summary>
    /// <param name="connectionId">The connection.</param>
    public IReadOnlyList<string> ChartsOf(string connectionId) =>
        [.. _byChart.Where(chart => chart.Value.ByConnection.ContainsKey(connectionId)).Select(chart => chart.Key)];

    /// <summary>The name of a viewer of a chart ("Viewer 2"), or <see langword="null"/> when the connection is not in it.</summary>
    /// <param name="chartId">The chart.</param>
    /// <param name="connectionId">The connection.</param>
    public string? ViewerNameOf(string chartId, string connectionId) =>
        ViewerOf(chartId, connectionId) is { } viewer ? $"Viewer {viewer.Number.InvariantText()}" : null;

    /// <summary>Whether anything is kept for <paramref name="chartId"/>.</summary>
    internal bool Holds(string chartId) => _byChart.ContainsKey(chartId);

    /// <inheritdoc />
    public bool HasSubscribers(string chartId) => Count(chartId) > 0;

    /// <inheritdoc />
    public int Count(string chartId)
        => _byChart.TryGetValue(chartId, out var viewers) ? viewers.ByConnection.Count : 0;
}

/// <summary>One join of a chart: the connection it came on, the number it was given, whether it patches, and the slot everything it
/// is sent goes through. A connection that leaves and comes back is another join with another number and another slot, so it is
/// another viewer, one that holds none of the pictures sent to the join before.</summary>
/// <param name="ConnectionId">The connection the viewer came on.</param>
/// <param name="Number">The number the chart gave the viewer, in the order of joining.</param>
/// <param name="Patches">Whether the viewer is sent only the parts that changed (<see cref="ChartSubscriptions.SubscribeToParts"/>).</param>
/// <param name="Slot">The viewer's own turn of sends, kept for the whole join.</param>
internal readonly record struct ChartViewer(string ConnectionId, int Number, bool Patches, ViewerSendSlot Slot)
{
    /// <summary>Hands the viewer a picture of the chart, sent in its turn in the form it is sent pictures in.</summary>
    /// <param name="picture">The picture.</param>
    /// <param name="clients">The hub's clients, which reach the viewer's connection.</param>
    internal void Show(ChartPicture picture, IHubClients<IChartHubClient> clients) =>
        Slot.SendNewest(picture, Patches, clients.Client(ConnectionId));

    /// <summary>Hands the viewer a message that takes the place of the one of the same key still waiting for it.</summary>
    /// <param name="key">What the message is the newest of.</param>
    /// <param name="clients">The hub's clients, which reach the viewer's connection.</param>
    /// <param name="message">The message, sent to the viewer's connection.</param>
    internal void Tell(ViewerMessageKey key, IHubClients<IChartHubClient> clients, Func<IChartHubClient, Task> message)
    {
        var client = clients.Client(ConnectionId);
        Slot.SendNewest(key, () => message(client));
    }

    /// <summary>Hands the viewer a message that is never dropped.</summary>
    /// <param name="clients">The hub's clients, which reach the viewer's connection.</param>
    /// <param name="message">The message, sent to the viewer's connection.</param>
    internal void TellAlways(IHubClients<IChartHubClient> clients, Func<IChartHubClient, Task> message)
    {
        var client = clients.Client(ConnectionId);
        Slot.SendAlways(() => message(client));
    }
}
