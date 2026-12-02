// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using MatPlotLibNet.AspNetCore;
using MatPlotLibNet.Interaction;
using MatPlotLibNet.Models;
using MatPlotLibNet.Rendering.Svg;
using MatPlotLibNet.Tests;
using MatPlotLibNet.Transforms;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MatPlotLibNet.Benchmarks.Publishing;

/// <summary>One chart on a real Kestrel server, viewed by a fast viewer A and a viewer B that stops reading after its first
/// picture, both over WebSockets and both patching: B either reads nothing more in its handler (the client still reads its socket)
/// or reads nothing more off the network (a relay between B and the server stops forwarding, as a stalled network does). It
/// publishes frames at a steady cadence without awaiting them, as a stream does, and prints what A received and when, how many
/// publishes were left pending, and what the sends of the hub do while B reads nothing: a send to one connection, to the group,
/// to the others of a group (the cursor relay) and the gesture of A that follows its cursor. It counts what the server drew per
/// publish and the process time of the publishing, so a stalled viewer can be seen to cost the server no more than a reading one.</summary>
/// <param name="frames">How many frames each timeline publishes.</param>
/// <param name="points">How many points the line of the chart has, which sets the size of what each frame sends.</param>
public sealed partial class SlowViewerRun(int frames, int points)
{
    private const string Chart = "slow-viewer";
    private static readonly TimeSpan Pending = TimeSpan.FromSeconds(2);

    /// <summary>Runs the healthy timeline, the stalled timeline and the probes, and returns the report.</summary>
    public async Task<string> ExecuteAsync()
    {
        using var asText = FrameFigure.AsText("slow-viewer");
        var report = new StringBuilder();
        report.AppendLine(CultureInfo.InvariantCulture, $"slow viewer: {frames} frames every {Timing.Cadence.TotalMilliseconds:0} ms, {points} points, Kestrel + WebSockets, both viewers patch");
        foreach (var stall in new[] { Stall.None, Stall.Handler, Stall.Network }) report.AppendLine(await TimelineAsync(stall));
        report.AppendLine(await ProbesAsync(Stall.Handler));
        report.AppendLine(await ProbesAsync(Stall.Network));
        return report.ToString();
    }

    /// <summary>How viewer B stops reading: not at all, in its handler (the client still reads the socket), or on the network (a
    /// relay between B and the server stops forwarding what the server sends).</summary>
    private enum Stall { None, Handler, Network }

    private static string Says(Stall stall) => stall switch
    {
        Stall.Handler => "B's handler stalls after its first picture",
        Stall.Network => "B's network stalls after its first picture",
        _ => "both viewers read",
    };

    private async Task<string> TimelineAsync(Stall stall)
    {
        await using var server = await LoopbackServer.StartAsync();
        await using var relay = new StalledNetwork(server.Port);
        var figure = FrameFigure.Line(points);
        await using var a = await PatchingViewer.JoinAsync(server.HubUrl, Chart, frames, stallAfterFirst: false);
        await using var b = await PatchingViewer.JoinAsync(stall == Stall.Network ? relay.HubUrl : server.HubUrl, Chart, frames, stallAfterFirst: stall == Stall.Handler);
        string order = string.Join(" ", server.Subscriptions.PartsConnectionsOf(Chart).Select(id => id == a.Id ? "A" : "B"));
        await server.Publisher.PublishSvgAsync(Chart, figure);
        await Timing.Until(() => a.Has(0) && b.Has(0));
        if (stall == Stall.Network) relay.Hold();
        long stalledAt = Stopwatch.GetTimestamp();
        long serverDroppedB = 0;
        var pendingOverTime = new StringBuilder();

        long heapBefore = GC.GetTotalMemory(forceFullCollection: true);
        long drawsBefore = server.Draws;
        var cpuBefore = Process.GetCurrentProcess().TotalProcessorTime;
        var published = new Task[frames + 1];
        var issuedAt = new long[frames + 1];
        int maxPending = 0;
        published[0] = Task.CompletedTask;
        for (int frame = 1; frame <= frames; frame++)
        {
            figure.SubPlots[0].Title = $"frame {frame}";
            issuedAt[frame] = Stopwatch.GetTimestamp();
            published[frame] = server.Publisher.PublishSvgAsync(Chart, figure);
            int pendingNow = published.Take(frame + 1).Count(t => !t.IsCompleted);
            maxPending = Math.Max(maxPending, pendingNow);
            if (frame % (frames / 8 == 0 ? 1 : frames / 8) == 0) pendingOverTime.Append(CultureInfo.InvariantCulture, $" f{frame}:{pendingNow}");
            await Task.Delay(Timing.Cadence);
        }

        double loopSeconds = (Stopwatch.GetTimestamp() - stalledAt) / (double)Stopwatch.Frequency;
        double cpuPerFrameMs = (Process.GetCurrentProcess().TotalProcessorTime - cpuBefore).TotalMilliseconds / frames;
        long draws = server.Draws - drawsBefore;
        long heapAtPeak = GC.GetTotalMemory(forceFullCollection: true) - heapBefore;
        int pendingAtPeak = published.Count(t => !t.IsCompleted);
        int aByPeak = Enumerable.Range(1, frames).Count(a.Has);
        bool aGotLast = await Timing.Until(() =>
        {
            if (serverDroppedB == 0 && server.Subscriptions.Count(Chart) < 2) serverDroppedB = Stopwatch.GetTimestamp();
            return a.Has(frames);
        }, TimeSpan.FromSeconds(60));
        int pendingAtEnd = published.Count(t => !t.IsCompleted);
        int completed = published.Skip(1).Count(t => t.IsCompleted);
        long heapHeld = GC.GetTotalMemory(forceFullCollection: true) - heapBefore;

        var latencies = Enumerable.Range(1, frames).Where(a.Has).Select(f => a.LatencyMs(f, issuedAt[f])).Order().ToArray();
        int firstMissed = Enumerable.Range(1, frames).FirstOrDefault(f => !a.Has(f));
        b.Release();
        relay.Release();
        bool drained = await Task.WhenAll(published).WaitAsync(TimeSpan.FromSeconds(60)).ContinueWith(t => t.IsCompletedSuccessfully);

        return string.Create(CultureInfo.InvariantCulture,
            $"""
             [{Says(stall)}] order of sends: {order}
               frame payload to a patcher : {a.BytesOfFrame(1)} chars
               A received                 : {latencies.Length}/{frames} frames, last frame received: {aGotLast}, first frame never received: {(firstMissed == 0 ? "none" : firstMissed)}
               A latency (ms)             : p50 {Timing.Percentile(latencies, 0.50):0.0}, p95 {Timing.Percentile(latencies, 0.95):0.0}, max {(latencies.Length == 0 ? 0 : latencies[^1]):0.0}
               B received                 : {b.Received} messages; B's connection closed: {Since(stalledAt, b.ClosedAt)} ({b.ClosedBy}); the server dropped B: {Since(stalledAt, serverDroppedB)}
               when the last frame was sent ({loopSeconds:0.0} s after the stall): {pendingAtPeak} publishes pending, A had {aByPeak}/{frames}, heap {heapAtPeak / 1024} KiB above the start
               publishes completed        : {completed}/{frames}; max pending at once {maxPending}; pending after the run {pendingAtEnd}
               pending over time          :{pendingOverTime}
               draws by the server        : {draws} for {frames} publishes; process time {cpuPerFrameMs:0.00} ms per frame (server and both clients)
               heap held after the run    : {heapHeld / 1024} KiB (server and both clients share the process)
               after B is released        : every publish ended: {drained}
             """);
    }

    private async Task<string> ProbesAsync(Stall stall)
    {
        await using var server = await LoopbackServer.StartAsync();
        await using var relay = new StalledNetwork(server.Port);
        var figure = FrameFigure.Line(points);
        var told = new List<FigureInteractionEvent>();
        server.Registry.Register(Chart, figure, options => options.Handle(new Recorder(told)));
        await using var a = await PatchingViewer.JoinAsync(server.HubUrl, Chart, int.MaxValue, stallAfterFirst: false);
        await using var b = await PatchingViewer.JoinAsync(stall == Stall.Network ? relay.HubUrl : server.HubUrl, Chart, int.MaxValue, stallAfterFirst: stall == Stall.Handler);
        await server.Publisher.PublishSvgAsync(Chart, figure);
        await Timing.Until(() => a.Has(0) && b.Has(0));
        if (stall == Stall.Network) relay.Hold();

        // Fill B's buffers: publish until one publish stays pending, or 5000 have not.
        int filled = 0;
        Task last = Task.CompletedTask;
        var pending = new List<Task>();
        while (filled < 5000)
        {
            figure.SubPlots[0].Title = $"frame {++filled}";
            last = server.Publisher.PublishSvgAsync(Chart, figure);
            pending.Add(last);
            if (!await Timing.Ends(last, TimeSpan.FromMilliseconds(500))) break;
        }

        var hub = server.Hub.Clients;
        int cursorsBefore = a.Cursors;
        bool toA = await Timing.Ends(hub.Client(a.Id).ReceiveCursor(Chart, "probe", "probe", 0, 1, 1), Pending);
        bool toB = await Timing.Ends(hub.Client(b.Id).ReceiveCursor(Chart, "probe", "probe", 0, 1, 1), Pending);
        var group = hub.Group(Chart).ReceiveCursor(Chart, "probe", "probe", 0, 2, 2);
        bool groupEnds = await Timing.Ends(group, Pending);
        bool aGotGroup = await Timing.Until(() => a.Cursors >= cursorsBefore + 2, Pending);

        // A zoom of A alone: the hub hands it to the session and returns, whatever B does.
        await a.Connection.SendAsync(nameof(ChartHub.OnZoom), new ZoomEvent(Chart, 0, 1, 2, 1, 2));
        bool zoomAloneTaken = await Timing.Until(() => Zooms(told) >= 1, Pending);

        // The cursor relay of A goes to the others of the group, B among them; then A zooms again.
        var cursorRelay = a.Connection.InvokeAsync(nameof(ChartHub.OnCursor), new CursorEventPayload(Chart, 0, 3, 3));
        bool relayEnds = await Timing.Ends(cursorRelay, Pending);
        await a.Connection.SendAsync(nameof(ChartHub.OnZoom), new ZoomEvent(Chart, 0, 2, 3, 2, 3));
        bool zoomTaken = await Timing.Until(() => Zooms(told) >= 2, Pending);

        b.Release();
        relay.Release();
        bool drained = await Task.WhenAll(pending.Append(group).Append(cursorRelay)).WaitAsync(TimeSpan.FromSeconds(60)).ContinueWith(t => t.IsCompletedSuccessfully);
        bool zoomAfterRelease = await Timing.Until(() => Zooms(told) >= 2, Timing.Patience);

        return string.Create(CultureInfo.InvariantCulture,
            $"""
             [probes: {Says(stall)}; a {a.BytesOfFrame(1)}-char frame]
               publishes before one stayed pending        : {filled} (at most 5000 are made)
               Clients.Client(A) send ends                : {toA}
               Clients.Client(B) send ends                : {toB}
               Clients.Group send ends                    : {groupEnds}; A received it meanwhile: {aGotGroup}
               A's OnCursor invocation ends              : {relayEnds}
               A's OnZoom alone reaches the session      : {zoomAloneTaken}
               A's OnZoom after its OnCursor reaches it  : {zoomTaken}; after B was released: {zoomAfterRelease}
               after B is released, every send ended      : {drained}
             """);
    }

    private static int Zooms(List<FigureInteractionEvent> told)
    {
        lock (told) return told.OfType<ZoomEvent>().Count();
    }

    private static string Since(long from, long at) =>
        at == 0 ? "never" : string.Create(CultureInfo.InvariantCulture, $"{(at - from) / (double)Stopwatch.Frequency:0.0} s after the stall");


    /// <summary>The handler of the chart's session: it keeps every event it is told.</summary>
    private sealed class Recorder(List<FigureInteractionEvent> told) : IChartEventHandler
    {
        public ValueTask OnEventAsync(FigureInteractionEvent evt, ChartEventContext context)
        {
            lock (told) told.Add(evt);
            return ValueTask.CompletedTask;
        }
    }
}
