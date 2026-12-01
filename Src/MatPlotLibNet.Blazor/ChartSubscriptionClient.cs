// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using MatPlotLibNet.Diagnostics;
using MatPlotLibNet.Interaction;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using MatPlotLibNet.Rendering.Svg;

namespace MatPlotLibNet.Blazor;

/// <summary>SignalR-based implementation of <see cref="IChartSubscriptionClient"/> for Blazor and .NET clients. It is
/// also what a live chart's script reaches the server through (<see cref="IChartGestureSender"/>) and hears about the
/// other viewers from (<see cref="IChartMessageSource"/>): one connection per viewer, owned here.
/// <para>Several components may share one client. Connecting again to the hub it is connected to keeps its one connection;
/// a chart is joined on the server when its first watcher subscribes and left when its last one unsubscribes; every chart
/// that is watched is joined again on a new connection (another hub, or one that came back after a network blip); and
/// every component registers its own handlers, each of which it takes away again.</para></summary>
public sealed class ChartSubscriptionClient : IChartSubscriptionClient, IChartGestureSender, IChartMessageSource
{
    private readonly IHubConnector _connector;

    private HubConnection? _hub;
    private IDisposable? _svgUpdatedToken;
    private IDisposable? _chartUpdatedToken;
    private IDisposable? _partsToken;
    private bool _disposed;

    // The one connection, by the hub it goes to: a second ConnectAsync to the same hub waits for the first instead of
    // tearing it down. Decided under the gate, as are the watcher counts.
    private readonly object _gate = new();
    private string? _hubUrl;
    private Task? _connecting;

    // Several callbacks can listen at once (two components showing one chart through this client), each a set that a callback
    // can leave; the old setters (OnSvgUpdated, OnChartUpdated) hold one registration of their own, which a later call replaces.
    private readonly ConcurrentDictionary<Guid, Func<string, string, Task>> _svgSubscribers = new();
    private readonly ConcurrentDictionary<Guid, Func<string, string, Task>> _chartSubscribers = new();
    private readonly ConcurrentDictionary<Guid, Func<string, JsonElement, Task>> _messageSubscribers = new();
    private IDisposable? _svgSetter;
    private IDisposable? _chartSetter;

    // How many watchers each chart has: the chart is joined on the server at the first and left at the last.
    private readonly Dictionary<string, int> _watchers = new(StringComparer.Ordinal);

    // The last whole document of every chart the server sends in parts: a part that arrives is put in place in it, and the
    // whole document is handed on, so a component never sees a part.
    private readonly ConcurrentDictionary<string, SvgPartsDocument> _documents = new();
    private readonly List<IDisposable> _messageTokens = [];

    /// <summary>Creates a client that is not yet connected; call <see cref="ConnectAsync"/> with the hub's URL to open its one connection.</summary>
    public ChartSubscriptionClient() : this(new SignalRHubConnector()) { }

    /// <summary>A client that connects and listens through <paramref name="connector"/>: a test hands it one that watches, or
    /// stands in for, the connection; every other client is made with SignalR's.</summary>
    internal ChartSubscriptionClient(IHubConnector connector) => _connector = connector;

    /// <inheritdoc/>
    public bool IsConnected => _hub?.State == HubConnectionState.Connected;

    /// <summary>The server's name for this connection, or <see langword="null"/> while not connected.</summary>
    internal string? ConnectionId => _hub?.ConnectionId;

    /// <inheritdoc/>
    /// <remarks>Connected, or connecting, to <paramref name="hubUrl"/> already (a second component sharing the client), the client
    /// keeps that connection and this call waits for it. To another hub, the connection there is let go of and a new one opened,
    /// on which every watched chart is joined again. A connect that failed is tried again by the next call.</remarks>
    public Task ConnectAsync(string hubUrl, CancellationToken ct = default)
    {
        lock (_gate)
        {
            if (_connecting is { IsFaulted: false, IsCanceled: false } && string.Equals(_hubUrl, hubUrl, StringComparison.Ordinal))
                return _connecting;

            var previous = _connecting ?? Task.CompletedTask;
            _hubUrl = hubUrl;
            return _connecting = ConnectAfterAsync(previous, hubUrl, ct);
        }
    }

    /// <summary>Opens the connection to <paramref name="hubUrl"/> once a connect still under way has ended, and joins every
    /// watched chart on it.</summary>
    private async Task ConnectAfterAsync(Task previous, string hubUrl, CancellationToken ct)
    {
        try { await previous.ConfigureAwait(false); } catch (Exception) { /* a connect that failed leaves nothing to wait for */ }

        // BUG B1(a): a prior _hub must be fully torn down before rebuilding — otherwise
        // it is silently orphaned and, thanks to WithAutomaticReconnect, keeps
        // reconnecting forever (zombie connection, resource leak).
        await DisposeCurrentHubAsync();

        var hub = _hub = _connector.Connect(hubUrl);

        // BUG B1(b): capture the On(...) tokens so they can be explicitly unregistered
        // (DisposeCurrentHubAsync) instead of being discarded, which made them
        // impossible to unregister short of disposing the whole hub.
        _svgUpdatedToken = _connector.Listen(hub, HubMethodNames.UpdateChartSvg, HandleSvgUpdatedAsync);
        _chartUpdatedToken = _connector.Listen(hub, HubMethodNames.UpdateChart, HandleChartUpdatedAsync);
        _partsToken = hub.On<string, SvgPartsMessage>(HubMethodNames.UpdateChartParts, HandlePartsAsync);
        RegisterMessageHandlers(hub);
        hub.Reconnected += _ => HandleReconnectedAsync();

        await StartAsync(hub, hubUrl, ct);
        await RejoinAsync(hub, ct);
    }

    /// <summary>Starts <paramref name="hub"/>. A server that answers at <paramref name="hubUrl"/> but maps no chart hub there
    /// answers SignalR's negotiation with 404, which SignalR throws as an <see cref="HttpRequestException"/> that names neither the
    /// address nor the missing call; that one case is refused with the reason that names both (<see cref="ChartReasons.HubNotMapped"/>),
    /// as an <see cref="HttpRequestException"/> of the same status that holds SignalR's as its cause, so a caller that catches it
    /// still does. Every other failure (no server, a refused handshake) is thrown as SignalR raises it.</summary>
    private static async Task StartAsync(HubConnection hub, string hubUrl, CancellationToken ct)
    {
        try
        {
            await hub.StartAsync(ct);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            throw ChartReasons.HubNotMapped.RefusalAs(text => new HttpRequestException(text, ex, ex.StatusCode), hubUrl);
        }
    }

    /// <summary>The messages about the other viewers and the tooltip the server computes for this one, each handed to the
    /// message subscribers as the name of the client method and its arguments.</summary>
    private void RegisterMessageHandlers(HubConnection hub)
    {
        _messageTokens.Add(hub.On<string, string>(HubMethodNames.ReceiveTooltipContent,
            (chartId, html) => DeliverMessageAsync(HubMethodNames.ReceiveTooltipContent, chartId, html)));
        _messageTokens.Add(hub.On<string, string, string, int, double, double>(HubMethodNames.ReceiveCursor,
            (chartId, viewerId, viewerName, axesIndex, x, y) =>
                DeliverMessageAsync(HubMethodNames.ReceiveCursor, chartId, viewerId, viewerName, axesIndex, x, y)));
        _messageTokens.Add(hub.On<string, string, string>(HubMethodNames.ViewChanged,
            (chartId, viewerId, viewerName) => DeliverMessageAsync(HubMethodNames.ViewChanged, chartId, viewerId, viewerName)));
        _messageTokens.Add(hub.On<string, string>(HubMethodNames.ViewerLeft,
            (chartId, viewerId) => DeliverMessageAsync(HubMethodNames.ViewerLeft, chartId, viewerId)));
    }

    private async Task DeliverMessageAsync(string method, params object[] args)
    {
        if (_messageSubscribers.IsEmpty) return;

        var json = JsonSerializer.SerializeToElement(args);
        foreach (var subscriber in _messageSubscribers.Values)
            await subscriber(method, json);
    }

    /// <summary>A lost connection that came back is a new connection to the server: it has none of the groups the old one
    /// joined. Every chart this client watches is subscribed to again, so a chart does not go silent for good after a network
    /// blip.</summary>
    internal Task HandleReconnectedAsync() => _hub is { } hub ? RejoinAsync(hub, CancellationToken.None) : Task.CompletedTask;

    /// <summary>The one way a connection joins the charts this client watches: on a new connection and on one that came back.
    /// A chart that cannot be joined is said as a diagnostic, and the others are joined still.</summary>
    private async Task RejoinAsync(HubConnection hub, CancellationToken ct)
    {
        string[] watched;
        lock (_gate) watched = [.. _watchers.Keys];

        foreach (var chartId in watched)
        {
            try
            {
                await SubscribeOnAsync(hub, chartId, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                ChartDiagnostics.Emit(ChartReasons.ResubscribeFailed.Diagnostic(chartId, ex.Message) with { Exception = ex });
            }
        }
    }

    /// <summary>Disposes the current hub's subscription tokens and the hub itself (if
    /// present), then clears both fields. Shared by <see cref="ConnectAsync"/> (before
    /// rebuilding a new hub) and <see cref="DisposeAsync"/> (final teardown).</summary>
    private async Task DisposeCurrentHubAsync()
    {
        _svgUpdatedToken?.Dispose();
        _svgUpdatedToken = null;
        _chartUpdatedToken?.Dispose();
        _chartUpdatedToken = null;
        _partsToken?.Dispose();
        _partsToken = null;
        _documents.Clear();
        foreach (var token in _messageTokens) token.Dispose();
        _messageTokens.Clear();

        if (_hub is not null)
        {
            var hub = _hub;
            _hub = null;
            try
            {
                await hub.DisposeAsync();
            }
            catch (Exception ex)
            {
                // Kept as catch-all (not narrowed to e.g. ObjectDisposedException/
                // InvalidOperationException) on purpose: Dispose/DisposeAsync must never throw
                // (standard .NET guidance — callers use `await using`/finally blocks that assume
                // teardown cannot fail), and an already-closing/closed hub racing with this dispose
                // is legitimate, not a bug. Narrowing here would let an unanticipated hub-internal
                // exception escape a teardown path, which is strictly worse than today. What
                // changes is observability: report the race via ChartDiagnostics so operators can
                // see it instead of it vanishing silently.
                ChartDiagnostics.Emit(ChartReasons.HubDisposeRaced.Diagnostic(ex.Message) with { Exception = ex });
            }
        }
    }

    internal async Task HandleSvgUpdatedAsync(string id, string svg)
    {
        if (SvgPartsDocument.IsWrapped(svg))
        {
            var document = new SvgPartsDocument(svg);
            _documents[id] = document;
            await DeliverSvgAsync(id, document.Plain);
            return;
        }

        _documents.TryRemove(id, out _);
        await DeliverSvgAsync(id, svg);
    }

    /// <summary>Puts the parts that changed in place in the last whole document of the chart and hands that document on. A
    /// part for a chart this client holds no whole document of, or one it cannot place, is left: the server sends the whole
    /// document again on the next change that needs it.</summary>
    internal Task HandlePartsAsync(string id, SvgPartsMessage parts) =>
        _documents.TryGetValue(id, out var document) && document.Apply(parts) ? DeliverSvgAsync(id, document.Plain) : Task.CompletedTask;

    private Task DeliverSvgAsync(string id, string svg) => DeliverAsync(_svgSubscribers, id, svg);

    internal Task HandleChartUpdatedAsync(string id, string json) => DeliverAsync(_chartSubscribers, id, json);

    /// <summary>Hands an update to every callback registered for its kind.</summary>
    private static async Task DeliverAsync(ConcurrentDictionary<Guid, Func<string, string, Task>> subscribers, string id, string payload)
    {
        foreach (var subscriber in subscribers.Values)
            await subscriber(id, payload);
    }

    /// <inheritdoc/>
    /// <remarks>One more watcher of the chart: the chart is joined on the server when it is the first, at once when the client is
    /// connected and else when it connects.</remarks>
    public async Task SubscribeAsync(string chartId, CancellationToken ct = default)
    {
        bool first;
        lock (_gate)
        {
            _watchers[chartId] = (first = !_watchers.TryGetValue(chartId, out int count)) ? 1 : count + 1;
        }

        if (first && _hub is { } hub) await SubscribeOnAsync(hub, chartId, ct);
    }

    /// <inheritdoc/>
    /// <remarks>One watcher of the chart less: the chart is left on the server when it was the last, so a component that goes
    /// leaves the others that show the chart through this client watching it.</remarks>
    public async Task UnsubscribeAsync(string chartId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            if (!_watchers.TryGetValue(chartId, out int count)) return;
            if (count > 1)
            {
                _watchers[chartId] = count - 1;
                return;
            }

            _watchers.Remove(chartId);
        }

        _documents.TryRemove(chartId, out _);
        if (_hub is { } hub) await hub.InvokeAsync(HubMethodNames.Unsubscribe, chartId, ct);
    }

    /// <summary>Subscribes as a viewer that patches; a server from before parts existed has no such method, and is subscribed
    /// to the old way, whole documents only.</summary>
    private static async Task SubscribeOnAsync(HubConnection hub, string chartId, CancellationToken ct)
    {
        try
        {
            await hub.InvokeAsync(HubMethodNames.SubscribeToParts, chartId, ct);
        }
        catch (HubException)
        {
            await hub.InvokeAsync(HubMethodNames.Subscribe, chartId, ct);
        }
    }

    /// <inheritdoc/>
    public void OnSvgUpdated(Func<string, string, Task> handler) => Replace(ref _svgSetter, SubscribeSvgUpdates(handler));

    /// <inheritdoc/>
    public IDisposable SubscribeSvgUpdates(Func<string, string, Task> handler) => Add(_svgSubscribers, handler);

    /// <inheritdoc/>
    public void OnChartUpdated(Func<string, string, Task> handler) => Replace(ref _chartSetter, SubscribeChartUpdates(handler));

    /// <inheritdoc/>
    public IDisposable SubscribeChartUpdates(Func<string, string, Task> handler) => Add(_chartSubscribers, handler);

    /// <inheritdoc/>
    public IDisposable SubscribeMessages(Func<string, JsonElement, Task> handler) => Add(_messageSubscribers, handler);

    /// <summary>Registers <paramref name="handler"/> in <paramref name="subscribers"/> and returns the token that takes it out.</summary>
    private static IDisposable Add<THandler>(ConcurrentDictionary<Guid, THandler> subscribers, THandler handler)
    {
        var key = Guid.NewGuid();
        subscribers[key] = handler;
        return new Unsubscription(() => subscribers.TryRemove(key, out _));
    }

    /// <summary>The registration of an old setter: the one it made before is taken out, as the setter always replaced it.</summary>
    private static void Replace(ref IDisposable? setter, IDisposable registration)
    {
        setter?.Dispose();
        setter = registration;
    }

    /// <inheritdoc/>
    public Task SendGestureAsync(string method, JsonElement payload, CancellationToken ct = default) =>
        _hub is { State: HubConnectionState.Connected } hub ? hub.SendAsync(method, payload, ct) : Task.CompletedTask;

    private sealed class Unsubscription(Action remove) : IDisposable
    {
        public void Dispose() => remove();
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;

        await DisposeCurrentHubAsync();
    }

    /// <summary>The parts of a chart's SVG that changed, as the server's <c>UpdateChartParts</c> carries them: each part is the
    /// whole <c>&lt;g data-mpl-part="…"&gt;</c> element, and a part that did not change is <see langword="null"/> or absent.</summary>
    /// <param name="RootTag">The root element's new opening tag with its line break, or <see langword="null"/>.</param>
    /// <param name="Background">The new background part, or <see langword="null"/>.</param>
    /// <param name="Overlay">The new part the figure draws above its subplots, or <see langword="null"/>.</param>
    /// <param name="Axes">The subplots that changed.</param>
    internal sealed record SvgPartsMessage(string? RootTag, string? Background, string? Overlay, IReadOnlyList<SvgAxesPartMessage>? Axes);

    /// <summary>One subplot that changed: its index and its new part.</summary>
    /// <param name="Index">The subplot's index.</param>
    /// <param name="Markup">The new part, the whole <c>&lt;g data-mpl-part="axes-…"&gt;</c> element.</param>
    internal readonly record struct SvgAxesPartMessage(int Index, string Markup);

    /// <summary>The last whole document of a chart, wrapped in its parts, into which every part the server sends is put in place
    /// of the part of the same name, so a component is handed a whole SVG while the wire carries only what changed. Every part
    /// of the document runs from its own <c>&lt;g data-mpl-part&gt;</c> to the next one; the last (the overlay) to the first
    /// script after it, or to the end of the document: text in a part is written escaped, so no part holds a script tag.</summary>
    internal sealed class SvgPartsDocument
    {
        /// <summary>A document to patch, as the server sent it whole.</summary>
        internal SvgPartsDocument(string wrapped) => Svg = wrapped;

        /// <summary>The document as it stands.</summary>
        internal string Svg { get; private set; }

        /// <summary>The document as the figure's <c>ToSvg</c> writes it, byte for byte, so a component is handed the same picture
        /// whether the server sent it whole or in parts: with its part groups when it carries a script (a script finds the plot an
        /// element belongs to by the part it stands in), else without them, each group's opening line and its closing
        /// <c>&lt;/g&gt;</c> line taken out with the line breaks the server wrote.</summary>
        internal string Plain
        {
            get
            {
                if (Svg.Contains("<script", StringComparison.Ordinal)) return Svg;
                var text = new System.Text.StringBuilder(Svg.Length);
                int at = 0;
                for (int start = Svg.IndexOf(SvgPartMarker.Opening, StringComparison.Ordinal); start >= 0;
                     start = Svg.IndexOf(SvgPartMarker.Opening, at, StringComparison.Ordinal))
                {
                    int end = EndOfPart(Svg, start);
                    text.Append(Svg, at, start - at);
                    int body = Svg.IndexOf('\n', start) + 1;
                    int close = Svg.LastIndexOf(SvgPartMarker.Closing, end - 1, end - body, StringComparison.Ordinal);
                    text.Append(Svg, body, close - body);
                    at = end;
                }

                return text.Append(Svg, at, Svg.Length - at).ToString();
            }
        }

        /// <summary>Whether <paramref name="svg"/> is a document in parts, which can be patched.</summary>
        internal static bool IsWrapped(string svg) => svg.Contains(SvgPartMarker.Opening, StringComparison.Ordinal);

        /// <summary>Puts every part of <paramref name="parts"/> in place of the part of the same name.</summary>
        /// <returns><see langword="false"/>, leaving the document as it was, when a part names one the document does not have:
        /// the document then waits for the server's next whole one.</returns>
        internal bool Apply(SvgPartsMessage parts)
        {
            string text = Svg;
            if (parts.RootTag is { } root)
            {
                int rootEnd = text.IndexOf('\n', StringComparison.Ordinal) + 1;
                text = root + text[rootEnd..];
            }

            var replacements = new List<string>();
            if (parts.Background is { } background) replacements.Add(background);
            foreach (var axes in parts.Axes ?? []) replacements.Add(axes.Markup);
            if (parts.Overlay is { } overlay) replacements.Add(overlay);

            foreach (var part in replacements)
            {
                if (NameOf(part) is not { } name) return false;
                int start = text.IndexOf(SvgPartMarker.Opening + name + "\"", StringComparison.Ordinal);
                if (start < 0) return false;
                int end = EndOfPart(text, start);
                text = text[..start] + part + text[end..];
            }

            Svg = text;
            return true;
        }

        /// <summary>The name a part's opening tag gives it, or <see langword="null"/> for markup that is not a part.</summary>
        private static string? NameOf(string part)
        {
            if (!part.StartsWith(SvgPartMarker.Opening, StringComparison.Ordinal)) return null;
            int close = part.IndexOf('"', SvgPartMarker.Opening.Length);
            return close < 0 ? null : part[SvgPartMarker.Opening.Length..close];
        }

        /// <summary>Where the part that begins at <paramref name="start"/> ends: at the next part, or at the first script after it,
        /// or at the end of the document.</summary>
        private static int EndOfPart(string text, int start)
        {
            int next = text.IndexOf(SvgPartMarker.Opening, start + SvgPartMarker.Opening.Length, StringComparison.Ordinal);
            if (next >= 0) return next;
            int script = text.IndexOf("<script", start, StringComparison.Ordinal);
            return script >= 0 ? script : text.LastIndexOf("</svg>", StringComparison.Ordinal);
        }
    }
}
