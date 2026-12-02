// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.ComponentModel;
using MatPlotLibNet.Animation;
using MatPlotLibNet.Interaction;
using MatPlotLibNet.Models;

namespace MatPlotLibNet.WinForms;

/// <summary>A Windows Forms control that renders a MatPlotLibNet <see cref="Models.Figure"/> natively via SkiaSharp: the figure set
/// through <see cref="Figure"/>, or each frame of an <see cref="AnimationSource"/>. Set <see cref="MplChartSurface.IsInteractive"/> to
/// <c>true</c> to enable pan / zoom / 3D rotation / brush-select interaction.</summary>
public sealed class MplChartControl : MplChartSurface
{
    private readonly AnimationSourceFollower _animation;
    private Figure? _figure;

    /// <summary>Creates a chart control.</summary>
    public MplChartControl()
    {
        // A frame arrives on the animation's own thread and a control may only be touched on the thread that made it.
        _animation = new AnimationSourceFollower(Post, fig => Figure = fig);
        Follows(_animation);
    }

    /// <summary>Gets or sets the <see cref="IAnimationSource"/> whose frames the control shows.</summary>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public IAnimationSource? AnimationSource
    {
        get => _animation.Source;
        set => _animation.Follow(value);
    }

    /// <summary>Gets or sets the <see cref="Models.Figure"/> rendered in this control. A control handed a different figure paints
    /// again; the host sees the new figure with that paint and aims at it, so pan and zoom act on the figure now on screen.</summary>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Figure? Figure
    {
        get => _figure;
        set
        {
            if (ReferenceEquals(_figure, value)) return;
            _figure = value;
            Invalidate();
        }
    }

    /// <inheritdoc />
    internal override Figure? Shown => Figure;
}
