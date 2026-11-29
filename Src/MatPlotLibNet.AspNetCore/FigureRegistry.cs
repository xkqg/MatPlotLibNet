// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using MatPlotLibNet.Interaction;
using MatPlotLibNet.Models;
using MatPlotLibNet.Models.Streaming;

namespace MatPlotLibNet.AspNetCore;

/// <summary>Per-chart registry of live <see cref="Figure"/> instances paired with a channel-based
/// pub/sub pipeline. Each registered chart gets one session with its own
/// unbounded channel and single reader task, so hub methods simply publish events (microseconds)
/// and return — mutation + re-render happens off the hub call stack.
/// <para>The registry is the one owner of a chart's identity. The id a figure is registered under is its
/// <see cref="Figure.ChartId"/>: the id its picture carries and every gesture comes back with. A figure without one is given it,
/// and a figure that already names another chart (built for another id, or held under one) is refused, so a figure is never
/// changed by two sessions under two gates. Registrations are decided one at a time; publishing an event takes no lock.</para>
///
/// The <see cref="Register(string, Figure, Action{ChartSessionOptions})"/> overload attaches
/// per-chart notification handlers (brush-select, hover); the overload without options attaches none.
/// <para>One id is one chart, still or streaming: the registry holds one session per id, so registering under an id that is
/// taken replaces what was there, whichever kind it was, and <see cref="UnregisterAsync"/> ends either kind.</para></summary>
public sealed class FigureRegistry
{
    private readonly ConcurrentDictionary<string, IRegisteredChart> _sessions = new();
    private readonly IChartPublisher _publisher;
    private readonly ICallerPublisher _callerPublisher;
    private readonly object _registration = new();

    /// <summary>The constructor dependency injection uses. <see cref="ICallerPublisher"/> is
    /// registered alongside <see cref="IChartPublisher"/> by
    /// <c>SignalRExtensions.AddMatPlotLibNetSignalR</c>.</summary>
    public FigureRegistry(IChartPublisher publisher, ICallerPublisher callerPublisher)
    {
        _publisher = publisher;
        _callerPublisher = callerPublisher;
    }

    /// <summary>Constructor for a caller that has no need for
    /// per-caller responses (e.g. unit tests that don't exercise <see cref="Interaction.HoverEvent"/>).
    /// Installs a no-op <see cref="ICallerPublisher"/> that silently drops tooltip sends.</summary>
    public FigureRegistry(IChartPublisher publisher)
        : this(publisher, NullCallerPublisher.Instance)
    {
    }

    /// <summary>Registers a figure under <paramref name="chartId"/> and starts its reader task.
    /// No notification handlers attached — use the <see cref="Register(string, Figure, Action{ChartSessionOptions})"/>
    /// overload if you want brush-select or hover callbacks. If a session already exists for
    /// the id, it is replaced: the new session starts once the old one has ended (a send of the old figure still under way
    /// included) and then sends its figure to the chart's viewers, so the old picture never lands after the new one.</summary>
    /// <exception cref="ArgumentException"><paramref name="chartId"/> is empty, or the figure's <see cref="Figure.ChartId"/>
    /// names another chart.</exception>
    public void Register(string chartId, Figure figure) =>
        RegisterCore(chartId, figure, new ChartSessionOptions());

    /// <summary>Registers a figure with per-chart notification handlers. Use the
    /// <paramref name="configure"/> action to attach brush-select and hover callbacks via
    /// <see cref="ChartSessionOptions.OnBrushSelect"/> and <see cref="ChartSessionOptions.OnHover"/>. The chart's identity and a
    /// replacement are as <see cref="Register(string, Figure)"/> says.</summary>
    /// <exception cref="ArgumentException"><paramref name="chartId"/> is empty, or the figure's <see cref="Figure.ChartId"/>
    /// names another chart.</exception>
    public void Register(string chartId, Figure figure, Action<ChartSessionOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var options = new ChartSessionOptions();
        configure(options);
        RegisterCore(chartId, figure, options);
    }

    /// <summary>Registers a streaming figure for server-push live updates. The streaming figure's
    /// <see cref="StreamingFigure.RenderRequested"/> event triggers automatic SVG publishing to
    /// all connected clients via <see cref="IChartPublisher"/>. The chart's identity and a replacement are as
    /// <see cref="Register(string, Figure)"/> says, for the stream's <see cref="StreamingFigure.Figure"/>.</summary>
    /// <exception cref="ArgumentException"><paramref name="chartId"/> is empty, or the stream's figure names another chart.</exception>
    public void RegisterStreaming(string chartId, StreamingFigure streamingFigure) =>
        RegisterStreamingCore(chartId, streamingFigure, new ChartSessionOptions());

    /// <summary>Registers a streaming figure with per-chart handlers, as
    /// <see cref="Register(string, Figure, Action{ChartSessionOptions})"/> does for a figure that does not stream. A viewer
    /// can zoom, pan and press Home on a streaming chart: the gestures are applied to the figure the stream also writes,
    /// and an axes the viewer has moved is left where they put it until Home hands it back to the scale mode.</summary>
    public void RegisterStreaming(string chartId, StreamingFigure streamingFigure, Action<ChartSessionOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var options = new ChartSessionOptions();
        configure(options);
        RegisterStreamingCore(chartId, streamingFigure, options);
    }

    private void RegisterStreamingCore(string chartId, StreamingFigure streamingFigure, ChartSessionOptions options) =>
        Hold(chartId, streamingFigure.Figure,
            takesOver => new StreamingChartSession(chartId, streamingFigure, _publisher, _callerPublisher, options, takesOver));

    private void RegisterCore(string chartId, Figure figure, ChartSessionOptions options) =>
        Hold(chartId, figure, takesOver => new ChartSession(chartId, figure, _publisher, _callerPublisher, options, takesOver: takesOver));

    /// <summary>Holds the session <paramref name="start"/> makes as the chart <paramref name="chartId"/>, whose figure is
    /// <paramref name="figure"/>: the figure takes the id, or is refused when it names another. A session this replaces is ended
    /// outside the decision, and the new one is made with the end of it to wait for (<see langword="null"/> when it replaces
    /// nothing). One registration decides at a time, so two at once can neither give one figure two ids nor leave a session that
    /// nobody ends.</summary>
    private void Hold(string chartId, Figure figure, Func<Task?, IRegisteredChart> start)
    {
        ArgumentException.ThrowIfNullOrEmpty(chartId);
        ArgumentNullException.ThrowIfNull(figure);
        IRegisteredChart? displaced;
        TaskCompletionSource? ended;
        lock (_registration)
        {
            if (figure.ChartId is { Length: > 0 } named && !string.Equals(named, chartId, StringComparison.Ordinal))
                throw new ArgumentException(
                    $"The figure is the chart '{named}' (its ChartId), so it cannot be registered as '{chartId}': its picture would carry '{named}' and no gesture would reach this registration. Register it under '{named}', or build the figure for '{chartId}'.",
                    nameof(figure));
            if (figure.ChartId != chartId) figure.ChartId = chartId;
            _sessions.TryGetValue(chartId, out displaced);
            ended = displaced is null ? null : new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _sessions[chartId] = start(ended?.Task);
        }

        if (displaced is not null) _ = EndAsync(displaced, ended!);
    }

    /// <summary>Ends a replaced session and then lets the session that replaced it start; a session that fails to end still lets
    /// it start, since there is nothing more of it to wait for.</summary>
    private static async Task EndAsync(IRegisteredChart displaced, TaskCompletionSource ended)
    {
        try
        {
            await displaced.DisposeAsync().ConfigureAwait(false);
        }
        finally
        {
            ended.SetResult();
        }
    }

    /// <summary>Ends the chart <paramref name="chartId"/>: disposes its session, still or streaming (a stream stops rendering
    /// and publishing, and takes no more gestures), and tells the publisher to let go of what it kept for the chart. Safe to
    /// call with an unknown id.</summary>
    public async ValueTask UnregisterAsync(string chartId)
    {
        IRegisteredChart? session;
        lock (_registration)
        {
            if (!_sessions.TryRemove(chartId, out session)) return;
        }

        await session.DisposeAsync().ConfigureAwait(false);
        await _publisher.ForgetAsync(chartId).ConfigureAwait(false);
    }

    /// <summary>Tells the publisher that nobody views <paramref name="chartId"/> any more, so it lets go of the picture it kept
    /// to send each viewer only what changed. The chart stays registered; its next publish starts afresh.</summary>
    internal Task ViewersLeftAsync(string chartId) => _publisher.ForgetAsync(chartId);

    /// <summary>Publishes an interaction event to the session for <paramref name="chartId"/>.
    /// Returns <see langword="true"/> if the write was accepted, <see langword="false"/> if the
    /// chart is not registered or the session is shutting down. Fire-and-forget — the caller
    /// does not await mutation or re-render.</summary>
    public bool Publish(string chartId, FigureInteractionEvent evt) =>
        _sessions.TryGetValue(chartId, out var session) && session.Gestures.TryWrite(evt);
}
