// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace MatPlotLibNet.Skia.Tests;

/// <summary>Loads the Skia assembly when the suite loads, so its module initializer has installed the text measurement and the glyph
/// outlines before the first test runs. That happens when something of the assembly is first used (or a save in one of its formats
/// loads it); an SVG drawn before any Skia call would otherwise be measured and written with the core's own, depending on the order the
/// tests run in.</summary>
internal static class SkiaSuiteInitializer
{
    [ModuleInitializer]
    internal static void LoadSkia() =>
        RuntimeHelpers.RunModuleConstructor(typeof(FigureSkiaExtensions).Module.ModuleHandle);
}
