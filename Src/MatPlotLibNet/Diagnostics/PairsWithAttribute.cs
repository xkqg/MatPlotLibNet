// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace MatPlotLibNet.Diagnostics;

/// <summary>Marks a parameter that must hold one value for each value of another parameter of the same method, the one
/// <see cref="Partner"/> names (<c>[PairsWith(Partner = nameof(x))] double[] y</c>): the method holds the two to that rule
/// (<c>ThrowIfNotPairedWith</c>, itself or through the method it hands both to), so the analyzer of the core package can say a call
/// whose two arrays are written with lengths that differ (<see cref="ChartReasons.ArraysDoNotPair"/>) before the program runs. The
/// analyzer reads it from the compiled library, by its name. The file is compiled into the analyzer as well, for that name, so it names
/// <c>System</c> itself: the analyzer has no implicit usings.</summary>
[System.AttributeUsage(System.AttributeTargets.Parameter)]
internal sealed class PairsWithAttribute : System.Attribute
{
    /// <summary>The name of the parameter this one pairs with.</summary>
    public string? Partner { get; set; }
}
