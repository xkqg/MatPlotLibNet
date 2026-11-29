// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace MatPlotLibNet.Interaction;

/// <summary>What a native control does with what it is fed from outside itself (a streaming figure, an animation source), in one
/// place: it follows the source it is given and lets go of the one before, lets go of the source while the control is off the screen
/// (unloaded, detached, its handler gone) and keeps it, and follows it again, once, when the control comes back. The source outlives
/// the control: followed while the control is gone it keeps the control alive and keeps asking it to draw, and let go of for good the
/// control froze on its last picture when it came back (a tab switched away and back). A leaf says only how it listens to a source and
/// how it stops (<see cref="Attach"/>, <see cref="Detach"/>); each package's surface tells the followers of its control when the
/// control leaves and comes back (<see cref="Leave"/>, <see cref="Return"/>).</summary>
/// <typeparam name="TSource">What the control is fed from.</typeparam>
internal abstract class ControlFollower<TSource> : IControlFollower where TSource : class
{
    private bool _away;

    /// <summary>The source the control is given now, followed or, while the control is away, kept; <see langword="null"/> for none.</summary>
    internal TSource? Source { get; private set; }

    /// <summary>Follows <paramref name="source"/> and lets go of the one before; <see langword="null"/> only lets go. While the
    /// control is away the source is kept and followed when it comes back.</summary>
    /// <param name="source">What the control is fed from now, or <see langword="null"/>.</param>
    internal void Follow(TSource? source)
    {
        if (Source is { } old && !_away) Detach(old);
        Source = source;
        if (source is not null && !_away) Attach(source);
    }

    /// <inheritdoc />
    public void Leave()
    {
        if (_away) return;
        _away = true;
        if (Source is { } source) Detach(source);
    }

    /// <inheritdoc />
    public void Return()
    {
        if (!_away) return;
        _away = false;
        if (Source is { } source) Attach(source);
    }

    /// <summary>Starts listening to <paramref name="source"/>.</summary>
    protected abstract void Attach(TSource source);

    /// <summary>Stops listening to <paramref name="source"/>.</summary>
    protected abstract void Detach(TSource source);
}

/// <summary>What a surface tells every follower of its control: the control left the screen, or came back to it.</summary>
internal interface IControlFollower
{
    /// <summary>The control left the screen: the source is let go of and kept.</summary>
    void Leave();

    /// <summary>The control is back on the screen: the source kept is followed again, once.</summary>
    void Return();
}
