// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace MatPlotLibNet;

/// <summary>The one time window the panels of a dashboard that have a clock show (<see cref="OpsDashboardBuilder.WithWindow"/>,
/// <see cref="SmallMultiplesBuilder.WithWindow"/>): the window that ends at <see cref="End"/> and reaches back by <see cref="Span"/>, pinned
/// on every such panel, the panels linked along their X axis.
/// <para>Pinned alone, the panels held the same limits only until a reader panned or zoomed one of them: the panel under the pointer
/// moved and the others stayed, so the rows of an ops screen showed different minutes, the drift the window is there to prevent. Linked
/// (the link <see cref="AxesBuilderLinkedAxesVerbs.ShareX"/> makes), a pan or a zoom of any of them moves them all, and the JSON keeps the
/// link. Every panel keeps the pinned limits of its own: a panel that shares an X axis is ranged from the data of both, and a window is
/// exact bounds, not the data's.</para></summary>
/// <param name="End">The right edge of the window, on the caller's clock.</param>
/// <param name="Span">How much time the window shows.</param>
internal readonly record struct SharedTimeWindow(DateTime End, TimeSpan Span)
{
    /// <summary>The key of the first panel of the window, whose X axis every further one shares.</summary>
    internal const string Key = "window";

    /// <summary>Pins the window on a panel of the dashboard that has a clock (<see cref="AxesBuilderScaleVerbs.PinTimeWindow"/>) and
    /// links the panel into the window: the first holds <see cref="Key"/>, every further one shares its X axis.</summary>
    /// <param name="axes">The panel.</param>
    /// <param name="panel">The place of the panel among the dashboard's panels that have a clock, counted from 0.</param>
    internal void PinOn(AxesBuilder axes, int panel)
    {
        axes.PinTimeWindow(End, Span);
        if (panel == 0)
        {
            axes.Axes.Key = Key;
        }
        else
        {
            axes.ShareX(Key);
        }
    }
}
