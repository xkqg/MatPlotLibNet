// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace MatPlotLibNet.AspNetCore;

/// <summary>Everything one viewer of a chart is sent goes through its slot, one send at a time, so a viewer whose sends do not end
/// (a network that stopped) holds up nobody else: whoever hands the slot something returns at once, and the slot sends it when the
/// send before it has ended.
/// <list type="bullet">
/// <item>The picture is newest-wins: the picture held, the one being sent and at most one waiting; a newer picture replaces the one
/// waiting, so a viewer that falls behind is sent the newest picture and not every one it missed.</item>
/// <item>A message with a key (who moved the view, the viewer's tooltip, where each other pointer is) is newest-of-key: a newer one
/// takes the place of the one of its key still waiting.</item>
/// <item>A message sent always (a viewer who left) is never dropped.</item>
/// <item>A waiting picture is sent before the waiting messages, which keep the order their keys were first handed in, so a viewer is
/// never told who moved the view before it is sent the picture of that move.</item>
/// </list>
/// <para>What must stay whole is one viewer's pair of the picture it holds and the newest one waiting for it: what it is sent is
/// worked out from the two, and a send that threw leaves it holding nothing, so its next picture is the whole document and never
/// the parts changed since a picture it may not hold. The slot owns the pair, and changes it only under its own lock.</para></summary>
internal sealed class ViewerSendSlot
{
    private readonly object _gate = new();
    private readonly List<Waiting> _waiting = [];
    private ChartPicture? _held;
    private bool _heldPatches;
    private ChartPicture? _newest;
    private bool _newestPatches;
    private IChartHubClient? _newestClient;
    private long _latest;
    private long _forgets;
    private bool _sending;
    private long _faultedSends;

    /// <summary>How many sends to the viewer threw. Each costs that send; a picture that failed is followed by the whole document.</summary>
    internal long FaultedSendCount => Interlocked.Read(ref _faultedSends);

    /// <summary>Hands the slot a picture of the chart. One older than a picture the slot was already handed is dropped, so two
    /// publishes at once leave the viewer with the later one, whatever order they reach the slot in.</summary>
    /// <param name="picture">The picture.</param>
    /// <param name="patches">Whether the viewer patches, which sets the form it is sent the picture in.</param>
    /// <param name="client">The viewer's connection.</param>
    internal void SendNewest(ChartPicture picture, bool patches, IChartHubClient client)
    {
        lock (_gate)
        {
            if (picture.Number <= _latest) return;
            _latest = picture.Number;
            _newest = picture;
            _newestPatches = patches;
            _newestClient = client;
            if (!Starts()) return;
        }

        _ = SendInTurnAsync();
    }

    /// <summary>Hands the slot a message that takes the place of the one of the same key still waiting.</summary>
    /// <param name="key">What the message is the newest of.</param>
    /// <param name="message">The send.</param>
    internal void SendNewest(ViewerMessageKey key, Func<Task> message) => Wait(new Waiting(key, message));

    /// <summary>Hands the slot a message that is never dropped.</summary>
    /// <param name="message">The send.</param>
    internal void SendAlways(Func<Task> message) => Wait(new Waiting(null, message));

    /// <summary>Lets go of the picture the viewer holds: the next picture it is sent is the whole document, a picture whose send is
    /// under way now included, which the viewer is not counted as holding when its send ends.</summary>
    internal void Forget()
    {
        lock (_gate)
        {
            _held = null;
            _forgets++;
        }
    }

    private void Wait(Waiting message)
    {
        lock (_gate)
        {
            int at = message.Key is { } key ? _waiting.FindIndex(waiting => waiting.Key == key) : -1;
            if (at >= 0) _waiting[at] = message;
            else _waiting.Add(message);
            if (!Starts()) return;
        }

        _ = SendInTurnAsync();
    }

    /// <summary>Whether the caller starts the sending: nobody is sending yet. Called under the lock.</summary>
    private bool Starts()
    {
        if (_sending) return false;
        _sending = true;
        return true;
    }

    /// <summary>Sends what waits, one send at a time, until nothing does. It runs on the thread that started it until a send does not
    /// end at once, and goes on where that send ends; a send that throws is counted and the next one is sent.</summary>
    private async Task SendInTurnAsync()
    {
        while (true)
        {
            ChartPicture? picture = null;
            bool patches = false;
            long forgets = 0;
            Func<Task> send;
            lock (_gate)
            {
                if (_newest is { } newest)
                {
                    var client = _newestClient!;
                    patches = _newestPatches;
                    var held = _heldPatches == patches ? _held : null;
                    picture = newest;
                    forgets = _forgets;
                    _newest = null;
                    _newestClient = null;
                    send = () => newest.SendAsync(client, held, patches);
                }
                else if (_waiting.Count > 0)
                {
                    send = _waiting[0].Message;
                    _waiting.RemoveAt(0);
                }
                else
                {
                    _sending = false;
                    return;
                }
            }

            bool sent = true;
            try
            {
                await send().ConfigureAwait(false);
            }
            catch (Exception)
            {
                // The send is lost, whatever threw it (a hub shutting down, a connection that broke); the viewer's turn goes on.
                Interlocked.Increment(ref _faultedSends);
                sent = false;
            }

            if (picture is null) continue;
            lock (_gate)
            {
                _held = sent && forgets == _forgets ? picture : null;
                _heldPatches = patches;
            }
        }
    }

    /// <summary>A message waiting for its turn; <see cref="Key"/> is <see langword="null"/> for one that is never dropped.</summary>
    private readonly record struct Waiting(ViewerMessageKey? Key, Func<Task> Message);
}

/// <summary>What a message waiting for a viewer is the newest of: a newer message of the same key takes its place, so a viewer behind
/// is sent who moved the view last, its own latest tooltip and where each other pointer is now, not every one it missed.</summary>
/// <param name="Kind">The kind of message.</param>
/// <param name="Of">Whose message it is, for a kind that every other viewer sends one of (a pointer); otherwise <see langword="null"/>.</param>
internal readonly record struct ViewerMessageKey(string Kind, string? Of)
{
    /// <summary>Who moved the shared view.</summary>
    internal static ViewerMessageKey ViewChange { get; } = new("view", null);

    /// <summary>The viewer's own tooltip.</summary>
    internal static ViewerMessageKey Tooltip { get; } = new("tooltip", null);

    /// <summary>Where the pointer of the viewer <paramref name="viewerId"/> is.</summary>
    /// <param name="viewerId">The connection of the viewer whose pointer it is.</param>
    /// <returns>The key.</returns>
    internal static ViewerMessageKey CursorOf(string viewerId) => new("cursor", viewerId);
}
