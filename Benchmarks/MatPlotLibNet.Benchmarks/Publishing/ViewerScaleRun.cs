// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.


using System.Diagnostics;
using System.Globalization;
using System.Text;
using MatPlotLibNet.AspNetCore;
using MatPlotLibNet.Models;

namespace MatPlotLibNet.Benchmarks.Publishing;

/// <summary>One chart on a real Kestrel server, viewed by many patching viewers that all read: how a server holds up as viewers
/// are added. It publishes frames at a steady cadence without awaiting them, as a stream does, and prints how many frames each
/// viewer received and how late, what the server drew per publish (one, however many look), the process time and the memory per
/// frame, and what the viewers held. Server and viewers share the process, so the process time counts both; the draw count and the
/// latency are the server's part of it. <see cref="SlowViewerRun"/> is the same rig with a viewer that stops reading.</summary>
/// <param name="viewers">How many viewers join the one chart.</param>
/// <param name="frames">How many frames are published.</param>
/// <param name="points">How many points the line of the chart has, which sets the size of what each frame sends.</param>
public sealed class ViewerScaleRun(int viewers, int frames, int points)
{
    private const string Chart = "viewer-scale";

    /// <summary>Joins the viewers, publishes the frames, and returns the report.</summary>
    public async Task<string> ExecuteAsync()
    {
        using var asText = FrameFigure.AsText("viewer-scale");
        await using var server = await LoopbackServer.StartAsync();
        var figure = FrameFigure.Line(points);

        long joinStart = Stopwatch.GetTimestamp();
        var crowd = new List<PatchingViewer>(viewers);
        try
        {
            for (int i = 0; i < viewers; i++) crowd.Add(await PatchingViewer.JoinAsync(server.HubUrl, Chart, frames, stallAfterFirst: false));
            double joinSeconds = (Stopwatch.GetTimestamp() - joinStart) / (double)Stopwatch.Frequency;
            await server.Publisher.PublishSvgAsync(Chart, figure);
            bool allSawFirst = await Timing.Until(() => crowd.All(v => v.Has(0)));

            long heapBefore = GC.GetTotalMemory(forceFullCollection: true);
            long drawsBefore = server.Draws;
            var cpuBefore = Process.GetCurrentProcess().TotalProcessorTime;
            long startedAt = Stopwatch.GetTimestamp();
            var published = new Task[frames];
            var issuedAt = new long[frames + 1];
            int maxPending = 0;
            for (int frame = 1; frame <= frames; frame++)
            {
                figure.SubPlots[0].Title = $"frame {frame}";
                issuedAt[frame] = Stopwatch.GetTimestamp();
                published[frame - 1] = server.Publisher.PublishSvgAsync(Chart, figure);
                maxPending = Math.Max(maxPending, published.Take(frame).Count(t => !t.IsCompleted));
                await Task.Delay(Timing.Cadence);
            }

            double loopSeconds = (Stopwatch.GetTimestamp() - startedAt) / (double)Stopwatch.Frequency;
            bool allGotLast = await Timing.Until(() => crowd.All(v => v.Has(frames)), TimeSpan.FromSeconds(60));
            double cpuPerFrameMs = (Process.GetCurrentProcess().TotalProcessorTime - cpuBefore).TotalMilliseconds / frames;
            long draws = server.Draws - drawsBefore;
            long heapHeld = GC.GetTotalMemory(forceFullCollection: true) - heapBefore;
            int bytesOfFrame = crowd[0].BytesOfFrame(1);

            var latencies = crowd.SelectMany(v => Enumerable.Range(1, frames).Where(v.Has).Select(f => v.LatencyMs(f, issuedAt[f]))).Order().ToArray();
            int received = crowd.Sum(v => Enumerable.Range(1, frames).Count(v.Has));
            int slowest = crowd.Min(v => Enumerable.Range(1, frames).Count(v.Has));
            bool drained = await Task.WhenAll(published).WaitAsync(TimeSpan.FromSeconds(60)).ContinueWith(t => t.IsCompletedSuccessfully);

            return string.Create(CultureInfo.InvariantCulture,
                $"""
                 viewer scale: {viewers} viewers, {frames} frames every {Timing.Cadence.TotalMilliseconds:0} ms, {points} points, Kestrel + WebSockets, all viewers patch
                   joined                     : {viewers} viewers in {joinSeconds:0.0} s; every viewer saw the first picture: {allSawFirst}
                   frame payload to a patcher : {bytesOfFrame} chars
                   received                   : {received}/{viewers * frames} frames; the viewer that received least: {slowest}/{frames}; every viewer got the last frame: {allGotLast}
                   latency (ms)               : p50 {Timing.Percentile(latencies, 0.50):0.0}, p95 {Timing.Percentile(latencies, 0.95):0.0}, p99 {Timing.Percentile(latencies, 0.99):0.0}, max {(latencies.Length == 0 ? 0 : latencies[^1]):0.0}
                   publishing                 : {loopSeconds:0.0} s for {frames} frames at a {Timing.Cadence.TotalMilliseconds:0} ms beat; max pending at once {maxPending}; every publish ended: {drained}
                   draws by the server        : {draws} for {frames} publishes; process time {cpuPerFrameMs:0.00} ms per frame (server and all viewers)
                   heap held after the run    : {heapHeld / 1024} KiB (server and all viewers share the process)
                 """);
        }
        finally
        {
            foreach (var viewer in crowd) await viewer.DisposeAsync();
        }
    }
}
