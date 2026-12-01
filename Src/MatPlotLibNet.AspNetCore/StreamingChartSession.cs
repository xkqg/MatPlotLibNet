// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Interaction;
using MatPlotLibNet.Models.Streaming;

namespace MatPlotLibNet.AspNetCore;

/// <summary>Server-side streaming session that subscribes to a <see cref="StreamingFigure"/>'s
/// <see cref="StreamingFigure.RenderRequested"/> event and publishes the rendered SVG to all
/// connected clients via <see cref="IChartPublisher"/>. Enables server-pushed streaming charts
/// to Blazor WASM, Angular, React, and Vue clients over SignalR.
/// <para>It also reads what the viewers do to the chart: a <see cref="ChartSession"/> drains their gestures onto the same
/// figure the stream writes. The two share one gate, so a gesture is never applied while a frame is being scaled and
/// rendered, nor the other way round; and while a viewer has moved an axes the scale mode leaves it alone
/// (<see cref="StreamingFigure.ApplyAxisScaling"/>) until Home gives it back.</para>
/// <para>A session ends when nothing of it can arrive any more: a frame still being published is cancelled and waited for, so a
/// chart registered again in its place starts after it. The library's publisher hands a frame to each viewer's own turn of sends and
/// returns, and a viewer is sent the newest frame it was handed, so nothing of the session lands after a picture published later.</para></summary>
internal sealed class StreamingChartSession : IRegisteredChart
{
    private readonly object _gate = new();
    private readonly IChartPublisher _publisher;
    private readonly StreamingFigure _streamingFigure;
    private readonly ChartSession _gestures;
    private readonly string _chartId;
    private readonly Task? _takesOver;
    private readonly CancellationTokenSource _ending = new();
    private Task _sending = Task.CompletedTask;
    private long _faultedPublishes;
    private bool _disposed;

    /// <param name="chartId">The chart the session is.</param>
    /// <param name="streamingFigure">The stream whose frames are sent.</param>
    /// <param name="publisher">Where each frame is sent.</param>
    /// <param name="callerPublisher">Where a viewer's own answers (a tooltip) are sent.</param>
    /// <param name="options">The handlers of the chart.</param>
    /// <param name="takesOver">The end of the session this one replaces; <see langword="null"/> when it replaces none. Until it
    /// has ended no frame is sent; the gesture reader then sends the figure as it stands, which holds every frame asked for since.</param>
    public StreamingChartSession(
        string chartId,
        StreamingFigure streamingFigure,
        IChartPublisher publisher,
        ICallerPublisher callerPublisher,
        ChartSessionOptions options,
        Task? takesOver = null)
    {
        _chartId = chartId;
        _streamingFigure = streamingFigure;
        _publisher = publisher;
        _takesOver = takesOver;
        _gestures = new ChartSession(chartId, streamingFigure.Figure, publisher, callerPublisher, options, _gate, takesOver);
        _streamingFigure.RenderRequested += OnRenderRequested;
    }

    /// <inheritdoc />
    public System.Threading.Channels.ChannelWriter<FigureInteractionEvent> Gestures => _gestures.Events.Writer;

    /// <summary>How many publishes of a frame failed. A failure costs that frame; the next one is published as usual.</summary>
    internal long FaultedPublishCount => Interlocked.Read(ref _faultedPublishes);

    private void OnRenderRequested()
    {
        if (_takesOver is { IsCompleted: false }) return;

        lock (_gate)
        {
            if (_disposed) return;
            _streamingFigure.ApplyAxisScaling();
            var publish = _publisher.PublishSvgAsync(_chartId, _streamingFigure.Figure, _ending.Token);

            // The send is not awaited, because the stream must not wait on a slow client, but it is observed (a send that fails
            // is counted instead of surfacing, much later, as an unobserved exception) and kept until it ends, for the end.
            var observed = ObserveAsync(publish);
            _sending = _sending.IsCompleted ? observed : Task.WhenAll(_sending, observed);
        }
    }

    private async Task ObserveAsync(Task publish)
    {
        try
        {
            await publish.ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // A send cancelled because the session ended is no failure; any other is counted, and costs that frame.
            if (ex is OperationCanceledException && _ending.IsCancellationRequested) return;
            Interlocked.Increment(ref _faultedPublishes);
        }
    }

    public async ValueTask DisposeAsync()
    {
        _streamingFigure.RenderRequested -= OnRenderRequested;
        Task sending;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            sending = _sending;
        }

        _ending.Cancel();
        await sending.ConfigureAwait(false);
        await _gestures.DisposeAsync().ConfigureAwait(false);
        _ending.Dispose();
        GC.SuppressFinalize(this);
    }
}
