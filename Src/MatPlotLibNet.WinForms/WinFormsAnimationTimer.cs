// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Animation;

namespace MatPlotLibNet.WinForms;

/// <summary>An <see cref="AnimationTimer"/> that ticks on the Windows Forms UI thread, through <see cref="System.Windows.Forms.Timer"/>.
/// Use it when tick handlers must touch controls.</summary>
public sealed class WinFormsAnimationTimer : AnimationTimer
{
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = (int)DefaultInterval.TotalMilliseconds };

    /// <summary>Creates a timer that ticks every 16 milliseconds (about 60 times a second) on the UI thread, once it is started.</summary>
    public WinFormsAnimationTimer() => _timer.Tick += RaiseTick;

    private protected override void Begin() => _timer.Start();

    private protected override void End() => _timer.Stop();

    private protected override void Retime(TimeSpan interval) => _timer.Interval = (int)interval.TotalMilliseconds;
}
