// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Reflection;
using SkiaSharp;
using SkiaSharp.Views.Desktop;

namespace MatPlotLibNet.Tests;

/// <summary>How a test paints a native chart control without a window: once, on an 800 by 600 Skia surface, by calling the surface's
/// own <c>OnPaintSurface</c> the way the toolkit does, so the control's host is aimed at the figure it showed. The one copy, linked
/// into the WPF and the Windows Forms suites (each hands over its own surface type and reads its own host).</summary>
internal static class SurfacePainter
{
    /// <summary>Paints <paramref name="control"/> once.</summary>
    /// <param name="control">The control to paint.</param>
    /// <param name="surface">The toolkit's <c>MplChartSurface</c> type, whose protected <c>OnPaintSurface</c> is called.</param>
    internal static void PaintOnce(object control, Type surface)
    {
        var info = new SKImageInfo(800, 600);
        using var canvas = SKSurface.Create(info);
        surface.GetMethod("OnPaintSurface", BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(control, [new SKPaintSurfaceEventArgs(canvas, info)]);
    }
}
