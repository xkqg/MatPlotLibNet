// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace MatPlotLibNet.Models.Series;

/// <summary>Shared predicates over a drawn series list — read by <see cref="Axes.HasFixedYRange"/> (the primary
/// list) and by a secondary axis slot's own series list, so the two never diverge on the same question
/// (CLAUDE.md §5: two layers deciding the same thing must use the same rule) — and which of them place no value.</summary>
internal static class SeriesListExtensions
{
    extension(IReadOnlyList<ISeries> series)
    {
        /// <summary>True when this list is non-empty and every series in it fixes its own Y range (a state
        /// timeline), so pan and zoom have nothing to move vertically.</summary>
        internal bool HasFixedYRange() => series.Count > 0 && series.All(s => s is ChartSeries { FixesYRange: true });

        /// <summary>The series of this list that hold data but place none of it (<see cref="ChartSeries.PlacesNoValueOf"/>), read from
        /// <paramref name="ranges"/>, the ranges they gave their axes, one per series in order (an axes' snapshot, which the overlays'
        /// follow): no value is walked again. A hidden series is not drawn anyway, so it is not named. Walked by index: a foreach over
        /// the list boxes its enumerator.</summary>
        /// <param name="ranges">The ranges the series gave, from the first series on.</param>
        /// <returns>The series; none (no list is made) when every series places a value.</returns>
        internal ChartSeries[] PlacingNoValue(DataRangeContribution[] ranges)
        {
            List<ChartSeries>? found = null;
            for (int i = 0; i < series.Count; i++)
            {
                if (series[i] is ChartSeries { Visible: true } chart && chart.PlacesNoValueOf(ranges[i])) (found ??= []).Add(chart);
            }

            return found is null ? [] : [.. found];
        }
    }
}
