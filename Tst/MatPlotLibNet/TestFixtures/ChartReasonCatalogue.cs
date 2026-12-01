// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Reflection;
using MatPlotLibNet.Diagnostics;

namespace MatPlotLibNet.Tests;

/// <summary>The reasons of the library's catalogue (<see cref="ChartReasons"/>), read from its fields, each with the name a part of the
/// library says it by: the one list the tests of the catalogue and of its documentation page read.</summary>
internal static class ChartReasonCatalogue
{
    /// <summary>Every reason, in the order the catalogue declares them.</summary>
    internal static IReadOnlyList<(string Name, ChartReason Reason)> Entries { get; } =
    [
        .. typeof(ChartReasons).GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(field => field.FieldType == typeof(ChartReason))
            .Select(field => (field.Name, (ChartReason)field.GetValue(null)!)),
    ];
}
