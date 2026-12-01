// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace MatPlotLibNet.Indicators;

/// <summary>An indicator given fewer bars than it needs before it has a value on every line (<see cref="Indicator.Shortfall"/>): how
/// many it was given and the fewest it needs.</summary>
/// <param name="Given">The bars the indicator is computed over.</param>
/// <param name="Needed">The fewest bars it has a value on every line over.</param>
internal readonly record struct BarShortfall(int Given, int Needed);
