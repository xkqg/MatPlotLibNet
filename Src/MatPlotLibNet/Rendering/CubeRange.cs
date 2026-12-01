// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Models.Series;

namespace MatPlotLibNet.Rendering;

/// <summary>What one pass over the extents of the series of a 3-D axes gives the draw (<c>AxesRangeExtensions.ComputeCubeRange</c>): the
/// cube it is drawn over and, from the same extents, which series place no value. The 3-D twin of <see cref="AxesRange"/>.</summary>
/// <param name="Box">The range of each axis of the cube.</param>
internal readonly record struct CubeRange(Box3D Box)
{
    /// <summary>The series of the axes that hold data but place none of it (<see cref="ChartSeries.PlacesNoValueOf"/>): none for almost
    /// every axes.</summary>
    internal ChartSeries[] PlacingNoValue { get; init; } = [];
}
