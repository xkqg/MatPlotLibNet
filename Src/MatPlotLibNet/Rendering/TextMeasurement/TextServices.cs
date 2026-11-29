// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Styling;

namespace MatPlotLibNet.Rendering.TextMeasurement;

/// <summary>What a draw measures and writes text with, read once when the draw begins: the installed metrics (and the glyphs they
/// read), the installed glyph outlines, and the generation of the fonts. A draw reads the process slots once, so metrics installed
/// in the middle of it (the Skia package loading on another thread) are what the next draw reads, and its layout and its texts are
/// measured alike. The generation is renewed when a font is registered: a subplot kept from a draw before it holds another
/// generation, and is drawn again in the new face.</summary>
/// <param name="Metrics">The installed metrics.</param>
/// <param name="Outlines">The glyph outlines an SVG writes its text as: the installed ones, unless <see cref="RcParamKeys.SvgFontType"/>
/// is <c>"none"</c>; <see langword="null"/> writes a text element.</param>
/// <param name="Generation">The generation of the fonts.</param>
/// <remarks>One instance is shared by every context of a draw, so a surface carries a reference, not the three values.</remarks>
internal sealed record TextServices(IFontMetrics Metrics, IGlyphPathProvider? Outlines, int Generation)
{
    private static int _generation;
    private static TextServices? _last;

    /// <summary>The text services installed now, for a draw that begins now, under the <see cref="RcParamKeys.SvgFontType"/> in force
    /// (a style context around the draw counts): the instance of the draw before while nothing was
    /// installed or registered since.</summary>
    internal static TextServices Current
    {
        get
        {
            var metrics = FontMetricsDefault.Current;
            var outlines = RcParams.Current.Get(RcParamKeys.SvgFontType, "path") is "none" ? null : GlyphPathProviderDefault.Current;
            var generation = Volatile.Read(ref _generation);
            var last = Volatile.Read(ref _last);
            if (last is not null && ReferenceEquals(last.Metrics, metrics) && ReferenceEquals(last.Outlines, outlines) && last.Generation == generation)
                return last;
            var now = new TextServices(metrics, outlines, generation);
            Volatile.Write(ref _last, now);
            return now;
        }
    }

    /// <summary>The text services of the draw <paramref name="ctx"/> belongs to: a library surface holds the ones read when it was
    /// made; a surface of the caller's has none of its own, and the installed ones are read.</summary>
    internal static TextServices Of(IRenderContext ctx) => ctx is ISurfaceRenderContext surface ? surface.Surface.Text : Current;

    /// <summary>A font was registered: every draw from now on is of a new generation, and a kept subplot of an older one is drawn again.</summary>
    internal static void Renew() => Interlocked.Increment(ref _generation);

    /// <summary>The metrics when they read the glyphs of a font (the Skia package's), else <see langword="null"/>: worked out once per
    /// snapshot, the one place the measuring seam (<see cref="TextExtentExtensions"/>) asks, so a measure tests no type of the metrics.</summary>
    internal IGlyphInkMetrics? GlyphInk { get; } = Metrics as IGlyphInkMetrics;

    /// <summary>Whether the outlines are set in the package's own faces (a shaping source: the Skia package's): the one test of
    /// whether a rich text is outlined, and so set in the faces of the math font set of the looks.</summary>
    internal bool OutlinesInPackageFaces => Outlines is IShapedGlyphPathProvider;
}
