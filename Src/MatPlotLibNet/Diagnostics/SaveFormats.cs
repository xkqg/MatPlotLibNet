// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace MatPlotLibNet.Diagnostics;

/// <summary>One format <c>Figure.Save</c> knows by its file extension: the package whose exporter writes it, and the reason a save in
/// it is refused when no exporter can. A row of <c>SaveFormats</c>.</summary>
internal readonly struct SaveFormat
{
    /// <summary>Makes the format of <paramref name="extension"/>, written by <paramref name="writer"/> and refused with
    /// <paramref name="refusal"/>.</summary>
    /// <param name="extension">The extension, with its dot, as <c>Save</c> reads it (lower case for a row of the table).</param>
    /// <param name="writer">The name of the assembly whose exporter writes it (<c>SaveFormats.Core</c> for the core's own); null when
    /// no package writes it from a figure.</param>
    /// <param name="refusal">The reason a save in this format is refused while its writer is not there (always, with no writer); null
    /// for a format the core writes, which is never refused.</param>
    internal SaveFormat(string extension, string? writer, ChartReason? refusal)
    {
        Extension = extension;
        Writer = writer;
        Refusal = refusal;
    }

    /// <summary>The extension, with its dot.</summary>
    internal string Extension { get; }

    /// <summary>The name of the assembly whose exporter writes the format; null when no package writes it from a figure.</summary>
    internal string? Writer { get; }

    /// <summary>The reason a save in the format is refused while its writer is not there; null for a format the core writes.</summary>
    internal ChartReason? Refusal { get; }

    /// <summary>Whether a save in the format is written where <paramref name="writerIsThere"/> says which packages are there: always
    /// for a format the core writes, never for one no package writes, and otherwise when its writer is. The save asks the running
    /// program (the package can be loaded), the analyzer the compilation (the package is referenced).</summary>
    /// <param name="writerIsThere">Tells whether the package of the name it is given is there; asked only for a format another
    /// package writes.</param>
    internal bool IsWritten(System.Func<string, bool> writerIsThere) => Refusal is null || Writer is { } writer && writerIsThere(writer);

    /// <summary>The values the holes of <see cref="Refusal"/>'s text are filled in with, the same where the save refuses and where the
    /// analyzer says it: the extension, and the formats that are written.</summary>
    internal object[] RefusalValues() => new object[] { Extension, SaveFormats.Written() };
}

/// <summary>The one table of the formats <c>Figure.Save</c> knows, by extension: who writes each and why a save in it is refused
/// when nothing can. The save seeds its registry from it and refuses from it, the analyzer of the core package says a save whose
/// extension is written in the call from it (<c>SaveFormatAnalyzer</c>), and the MCP server and <c>MatPlotLibNet.Skia</c> read their
/// extensions here, so no project spells <c>".png"</c> a second time.</summary>
/// <remarks>A file of its own beside the catalogue, held to the same <c>netstandard2.0</c> subset (no record, no <c>init</c>, no
/// interpolation, no implicit usings), because the analyzer compiles it by link as it compiles the catalogue. What only the save reads
/// (the format of an extension no row holds) is in the core's part of the class, <c>SaveFormats.Unknown.cs</c>, so the analyzer
/// carries no code it never runs.</remarks>
internal static partial class SaveFormats
{
    /// <summary>The name of the core assembly, the writer of the formats it writes itself.</summary>
    internal const string Core = "MatPlotLibNet";

    /// <summary>The name of the package that writes PNG and PDF.</summary>
    internal const string Skia = "MatPlotLibNet.Skia";

    /// <summary>An SVG document, the core's own drawing.</summary>
    internal const string Svg = ".svg";

    /// <summary>The figure as JSON, which reads back as the same figure.</summary>
    internal const string Json = ".json";

    /// <summary>A PNG picture.</summary>
    internal const string Png = ".png";

    /// <summary>A PDF page.</summary>
    internal const string Pdf = ".pdf";

    /// <summary>A GIF animation, saved from an animation's builder, never from a figure.</summary>
    internal const string Gif = ".gif";

    /// <summary>Every format, the ones that are written first, in the order a refusal names them.</summary>
    internal static readonly SaveFormat[] All =
    {
        new SaveFormat(Svg, Core, null),
        new SaveFormat(Json, Core, null),
        new SaveFormat(Png, Skia, ChartReasons.SaveNeedsSkia),
        new SaveFormat(Pdf, Skia, ChartReasons.SaveNeedsSkia),
        new SaveFormat(Gif, null, ChartReasons.SaveGifNeedsAnimation),
    };

    /// <summary>The extension a save reads the format of <paramref name="path"/> from: the part after the last dot of its last
    /// segment, with the dot, in lower case; empty when the path has none.</summary>
    /// <param name="path">The path of the file, as the save is given it.</param>
    internal static string ExtensionOf(string path) => System.IO.Path.GetExtension(path).ToLowerInvariant();

    /// <summary>The row of the table for <paramref name="extension"/> (any case); null for an extension the table does not hold,
    /// which only a transform registered while the program runs can write.</summary>
    /// <param name="extension">The extension, with its dot.</param>
    internal static SaveFormat? Row(string extension)
    {
        foreach (SaveFormat format in All)
        {
            if (string.Equals(format.Extension, extension, System.StringComparison.OrdinalIgnoreCase)) return format;
        }

        return null;
    }

    /// <summary>The formats that are written, for a refusal to name: each extension, with the package that writes it when that is
    /// not the core (".svg, .json, .png (with MatPlotLibNet.Skia), ...").</summary>
    internal static string Written()
    {
        string written = "";
        foreach (SaveFormat format in All)
        {
            if (format.Writer is null) continue;
            written += (written.Length == 0 ? "" : ", ") + format.Extension + (format.Writer == Core ? "" : " (with " + format.Writer + ")");
        }

        return written;
    }
}
