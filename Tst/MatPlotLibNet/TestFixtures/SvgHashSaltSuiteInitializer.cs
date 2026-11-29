// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MatPlotLibNet.Styling;

namespace MatPlotLibNet.Tests.TestFixtures;

/// <summary>Pins the salt the ids of an SVG are hashed with for the whole suite, as matplotlib's own test setup pins
/// <c>svg.hashsalt</c>: a figure takes a salt of its own otherwise, so two figures built from the same code (one drawn, one read
/// back from JSON) would write other ids and no picture could be compared byte for byte. A test of the unpinned default sets the
/// salt empty in a scope (<c>Plt.Style.Context</c>).</summary>
internal static class SvgHashSaltSuiteInitializer
{
    /// <summary>The salt every figure of the suite is hashed with.</summary>
    internal const string Salt = "matplotlibnet-tests";

    [ModuleInitializer]
    internal static void PinTheSalt() => RcParams.Default.Set(RcParamKeys.SvgHashSalt, Salt);
}
