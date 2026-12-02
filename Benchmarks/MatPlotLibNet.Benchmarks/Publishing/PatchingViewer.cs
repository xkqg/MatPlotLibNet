// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.


using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using MatPlotLibNet.AspNetCore;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace MatPlotLibNet.Benchmarks.Publishing;

/// <summary>One viewer: a patching WebSocket connection that notes when each frame arrived and what it weighed, and, when told
/// to, never returns from its first picture until it is released.</summary>
internal sealed partial class PatchingViewer : IAsyncDisposable
{
    private readonly long[] _arrived;
    private readonly int[] _sizes;
    private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly bool _stall;
    private int _received;
    private int _cursors;

    private PatchingViewer(HubConnection connection, int frames, bool stall)
    {
        Connection = connection;
        int slots = Math.Min(frames, 100_000) + 1;
        _arrived = new long[slots];
        _sizes = new int[slots];
        _stall = stall;
        connection.On<string, string>("UpdateChartSvg", (_, svg) => TookAsync(svg, svg.Length));
        connection.On<string, ChartSvgParts>("UpdateChartParts", (_, parts) =>
            TookAsync(string.Concat(parts.Axes.Select(axes => axes.Markup)), parts.Axes.Sum(axes => axes.Markup.Length)));
        connection.On<string, string, string, int, double, double>("ReceiveCursor", (_, _, _, _, _, _) => Interlocked.Increment(ref _cursors));
        connection.Closed += error =>
        {
            ClosedBy = error?.GetType().Name ?? "closed by us";
            ClosedAt = Stopwatch.GetTimestamp();
            return Task.CompletedTask;
        };
    }

    public HubConnection Connection { get; }

    public string Id => Connection.ConnectionId!;

    public int Received => Volatile.Read(ref _received);

    public int Cursors => Volatile.Read(ref _cursors);

    public long ClosedAt { get; private set; }

    public string ClosedBy { get; private set; } = "open";

    public static async Task<PatchingViewer> JoinAsync(string url, string chart, int frames, bool stallAfterFirst)
    {
        var connection = new HubConnectionBuilder().WithUrl(url, HttpTransportType.WebSockets).Build();
        var viewer = new PatchingViewer(connection, frames, stallAfterFirst);
        await connection.StartAsync();
        await connection.InvokeAsync(nameof(ChartHub.SubscribeToParts), chart);
        return viewer;
    }

    public bool Has(int frame) => frame < _arrived.Length && Volatile.Read(ref _arrived[frame]) != 0;

    public double LatencyMs(int frame, long issuedAt) => (_arrived[frame] - issuedAt) * 1000.0 / Stopwatch.Frequency;

    public int BytesOfFrame(int frame) => frame < _sizes.Length ? _sizes[frame] : 0;

    public void Release() => _released.TrySetResult();

    private async Task TookAsync(string text, int size)
    {
        if (FrameNumber().Match(text) is { Success: true } match
            && int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) is var frame && frame < _arrived.Length)
        {
            _sizes[frame] = size;
            Volatile.Write(ref _arrived[frame], Stopwatch.GetTimestamp());
        }

        if (Interlocked.Increment(ref _received) == 1 && _stall) await _released.Task;
    }

    public async ValueTask DisposeAsync()
    {
        Release();
        await Connection.DisposeAsync();
    }

    [GeneratedRegex(@"frame (\d+)<")]
    private static partial Regex FrameNumber();
}
