// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Interaction;

namespace MatPlotLibNet.Wpf.Tests;

/// <summary>What every WPF test does to a control it holds: it paints it the way WPF does. (The single-threaded apartment a WPF element
/// needs is the shared <c>StaThreadExtensions</c>, and the paint itself the shared <c>SurfacePainter</c>.)</summary>
internal static class WpfTestExtensions
{
    /// <param name="control">The control to paint.</param>
    extension(MplChartSurface control)
    {
        /// <summary>Paints the control once, as WPF does (<c>OnPaintSurface</c>), so its host is aimed at the figure it showed.</summary>
        /// <returns>The control's host.</returns>
        public InteractionHost PaintedOnce()
        {
            SurfacePainter.PaintOnce(control, typeof(MplChartSurface));
            return control.Host;
        }
    }
}
