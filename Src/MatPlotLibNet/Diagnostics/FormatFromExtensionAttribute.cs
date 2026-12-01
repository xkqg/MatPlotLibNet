// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace MatPlotLibNet.Diagnostics;

/// <summary>Marks the path of a save that picks the format from the path's extension (<c>[FormatFromExtension] string path</c>): the
/// method reads the format from it (<c>SaveFormats.ExtensionOf</c>), itself or through the save it hands the path to, so the analyzer
/// of the core package can say a save whose extension the program cannot write (<see cref="ChartReasons.SaveNeedsSkia"/>,
/// <see cref="ChartReasons.SaveGifNeedsAnimation"/>) before the program runs. The analyzer reads it from the compiled library, by its
/// name. The file is compiled into the analyzer as well, for that name, so it names <c>System</c> itself: the analyzer has no implicit
/// usings.</summary>
[System.AttributeUsage(System.AttributeTargets.Parameter)]
internal sealed class FormatFromExtensionAttribute : System.Attribute
{
}
