// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Interaction;

namespace MatPlotLibNet.Skia;

/// <summary>What a native control that draws with Skia (WPF, Windows Forms, Avalonia, Uno) holds for as long as it is on the screen:
/// its painter, and the followers of what it is fed from outside itself (a streaming figure, an animation source). The controls of the
/// toolkits share no base type, so each holds one of these and says only when its screen goes (<see cref="Release"/>) and when it
/// comes back (<see cref="Return"/>).</summary>
internal sealed class SurfaceLifetime
{
    private readonly ControlFollowers _followers = new();

    /// <summary>The control's painter, which keeps between paints a recording of every subplot that did not change.</summary>
    internal SkiaChartPainter Painter { get; } = new();

    /// <summary>Adds a follower of the control, to let go of its source while the control is off the screen and to follow it again
    /// when it comes back.</summary>
    /// <param name="follower">The follower the control's leaf made.</param>
    internal void Follows(IControlFollower follower) => _followers.Add(follower);

    /// <summary>The control left the screen: what its painter recorded of the figure goes, so shown again it paints from scratch, and
    /// the followers let go of the sources they follow, which outlive the control (kept, to be followed again).</summary>
    internal void Release()
    {
        Painter.Dispose();
        _followers.Leave();
    }

    /// <summary>The control is back on the screen: its followers follow the sources they kept, once.</summary>
    internal void Return() => _followers.Return();
}
