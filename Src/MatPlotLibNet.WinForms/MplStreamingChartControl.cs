// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.ComponentModel;
using MatPlotLibNet.Interaction;
using MatPlotLibNet.Models;
using MatPlotLibNet.Models.Streaming;

namespace MatPlotLibNet.WinForms;

/// <summary>A Windows Forms control that renders a <see cref="Models.Streaming.StreamingFigure"/> and redraws itself when streamed data
/// arrives.</summary>
/// <remarks>
/// <para>Bind the figure once and leave it there. The figure keeps its identity while its data moves, so this control listens to the
/// figure instead of waiting for a different one.</para>
/// <para>The figure raises <see cref="StreamingFigure.RenderRequested"/> on a thread pool thread, so the request is marshalled to the
/// control's thread before anything touches it. The wiring is the one every native streaming control composes (the library's
/// streaming follower); this control hands it its marshalling and its invalidate, and lets go of the figure while it has no window
/// and follows it again when it has one: the figure outlives the control, and would otherwise keep invalidating a dead one.</para>
/// </remarks>
public sealed class MplStreamingChartControl : MplChartSurface
{
    private readonly StreamingFigureFollower _follower;

    /// <summary>Initializes a new streaming chart control.</summary>
    public MplStreamingChartControl()
    {
        _follower = new StreamingFigureFollower(Post, Invalidate);
        Follows(_follower);
    }

    /// <summary>Gets or sets the <see cref="Models.Streaming.StreamingFigure"/> to render. The figure followed is the one bound now;
    /// the one bound before is let go of.</summary>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public StreamingFigure? StreamingFigure
    {
        get => _follower.Source;
        set => _follower.Follow(value);
    }

    /// <inheritdoc />
    internal override Figure? Shown => StreamingFigure?.Figure;

    /// <inheritdoc />
    /// <remarks>The follower's redraw: the limits follow the data, then the control is drawn.</remarks>
    private protected override void Repaint() => _follower.Redraw();
}
