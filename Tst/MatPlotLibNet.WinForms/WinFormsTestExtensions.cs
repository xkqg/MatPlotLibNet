// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Reflection;
using MatPlotLibNet.Interaction;

namespace MatPlotLibNet.WinForms.Tests;

/// <summary>What every Windows Forms test does to a control it holds: it paints it the way Windows Forms does, and takes it through
/// the life of its window handle. (The single-threaded apartment a control needs is the shared <c>StaThreadExtensions</c>, and the paint
/// itself the shared <c>SurfacePainter</c>.)</summary>
internal static class WinFormsTestExtensions
{
    /// <param name="control">The control to act on.</param>
    extension(MplChartSurface control)
    {
        /// <summary>Paints the control once, as the control does (<c>OnPaintSurface</c>), so its host is aimed at the figure it showed.</summary>
        /// <returns>The control's host.</returns>
        public InteractionHost PaintedOnce()
        {
            SurfacePainter.PaintOnce(control, typeof(MplChartSurface));
            return control.Host;
        }

        /// <summary>Gives the control its window handle, as showing it does, so it can be marshalled to and its followers follow.</summary>
        public void GivenAWindow() => _ = control.Handle;

        /// <summary>Takes the window handle away, as removing the control from its form does, without disposing the control.</summary>
        public void LosesItsWindow() =>
            typeof(Control).GetMethod("DestroyHandle", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(control, null);
    }
}
