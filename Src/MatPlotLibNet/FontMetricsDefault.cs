// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Rendering;
using MatPlotLibNet.Rendering.TextMeasurement;

namespace MatPlotLibNet;

/// <summary>The text measurement strategy used by every <see cref="IRenderContext"/>. One replaceable slot,
/// separated from every other default.</summary>
/// <remarks>Defaults to <see cref="DefaultFontMetrics"/> (per-character width table, pure
/// managed). <c>MatPlotLibNet.Skia</c>'s module initializer replaces this with a Skia-backed implementation so
/// SVG and PNG output share the same layout metrics.</remarks>
public static class FontMetricsDefault
{
    private static volatile IFontMetrics _current = new DefaultFontMetrics();

    /// <summary>Gets or sets the default text measurement strategy.</summary>
    /// <exception cref="ArgumentNullException">The value set is <see langword="null"/>.</exception>
    public static IFontMetrics Current
    {
        get => _current;
        set => _current = value ?? throw new ArgumentNullException(nameof(value));
    }
}
