// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Diagnostics;
using MatPlotLibNet.Models;
using MatPlotLibNet.Rendering.Svg;
using MatPlotLibNet.Transforms;

namespace MatPlotLibNet;

/// <summary>Extension methods for converting a <see cref="Figure"/> to various output formats.</summary>
public static class FigureExtensions
{
    // The registry starts with the format core writes itself through a transform (SVG; JSON is the serializer's) and, for each
    // format of the table that can be refused, the transform that stands for it: .png and .pdf load MatPlotLibNet.Skia the first
    // time they are saved, whose exporters then take their place; .gif is refused for good.
    private static readonly NamedTable<string, IFigureTransform> TransformRegistry = SeededTransforms();

    private static NamedTable<string, IFigureTransform> SeededTransforms()
    {
        var table = new NamedTable<string, IFigureTransform>();
        table.Set(SaveFormats.Svg, new SvgTransform());
        foreach (var format in SaveFormats.All)
        {
            if (format.Refusal is not null) table.Set(format.Extension, new RefusingTransform(format));
        }

        return table;
    }

    /// <summary>Registers a transform globally for a file extension (e.g., ".png"). Call once at startup.</summary>
    public static void RegisterTransform(string extension, IFigureTransform transform) =>
        TransformRegistry.Set(NormalizeExtension(extension), transform);

    /// <summary>The transform registered now for <paramref name="extension"/> (lower case, with its dot), or <see langword="null"/>.
    /// A transform that stands for a format reads it again once its writer's package has registered its exporter.</summary>
    /// <param name="extension">The extension, as the registry keeps it.</param>
    internal static IFigureTransform? TransformFor(string extension) => TransformRegistry.Get(extension);

    extension(Figure figure)
    {
        /// <summary>Binds the figure to a transform, returning a fluent <see cref="TransformResult"/> for output.</summary>
        public TransformResult Transform(IFigureTransform transform) =>
            new(figure, transform);

        /// <summary>Renders the figure as a standalone SVG string.</summary>
        public string ToSvg() => SvgRendererDefault.Current.Render(figure);

        /// <summary>The figure's accessible name — what the SVG <c>&lt;title&gt;</c> says and what the data table's
        /// caption says, from one rule: the <see cref="Figure.AltText"/> an author wrote, else the
        /// <see cref="Figure.Title"/>, else, for a tile row that deliberately carries no title, the labels of its
        /// <see cref="Models.Series.StatTileSeries"/> joined by " · ". Empty when none of the three names it.</summary>
        public string AccessibleName()
        {
            if (figure.AltText is not null) return figure.AltText;
            if (figure.Title is not null) return figure.Title;
            var labels = new List<string>();
            foreach (var axes in figure.SubPlots)
                foreach (var series in axes.Series)
                    if (series is Models.Series.StatTileSeries { Label: { Length: > 0 } label })
                        labels.Add(label);
            return string.Join(" · ", labels);
        }

        /// <summary>Serializes the figure to JSON.</summary>
        public string ToJson(bool indented = false) =>
            ChartSerializerDefault.Current.ToJson(figure, indented);

        /// <summary>Saves the figure as an SVG file.</summary>
        public void SaveSvg(string path) =>
            path.ReplaceFileWith(figure.ToSvg());

        /// <summary>Saves the figure to a file. The format follows the extension of <paramref name="path"/>: .json writes the
        /// figure as JSON, .svg an SVG, and with <c>MatPlotLibNet.Skia</c> referenced .png a PNG and .pdf a PDF. The save loads
        /// that package by its name the first time it needs it, so a program that references it calls none of its members. A
        /// path with no extension gets ".svg" added, and an extension a transform is registered for
        /// (<see cref="RegisterTransform"/>) is written by that transform. Every other save is refused, because an SVG document
        /// under its name would open as a broken file: a .png or .pdf without the package, a .gif always (an animation is saved
        /// from its <c>AnimationBuilder</c>), and an extension no format claims (.jpg, .webp, ...), whose refusal names the
        /// formats that are written.
        /// <para><paramref name="options"/> hands the format the settings it can use: the resolution sizes a PNG, the
        /// indentation and the number of decimals shape an SVG, the title and the author go into an SVG, a PNG and a PDF.
        /// Settings a format cannot use leave its file alone (see <see cref="SaveOptions"/> for each); JSON uses none of
        /// them. Without options the file is the figure's own.</para>
        /// <para>The file is written only when the export has succeeded, so a save that fails leaves the file that was
        /// there.</para></summary>
        /// <exception cref="ArgumentOutOfRangeException">A setting of <paramref name="options"/> is outside what its
        /// format accepts (for example <see cref="SaveOptions.SvgDecimalPrecision"/> outside 0 to 15), or the resolution
        /// of a PNG is not positive.</exception>
        /// <exception cref="InvalidOperationException">The extension is .png or .pdf and the program does not reference
        /// <c>MatPlotLibNet.Skia</c>, it is .gif, or it is no format the library writes and no transform is registered for it.
        /// The exception's <see cref="Exception.HelpLink"/> holds the id of the reason. Nothing is written and a file that was
        /// there stays.</exception>
        public void Save([FormatFromExtension] string path, SaveOptions? options = null)
        {
            var ext = SaveFormats.ExtensionOf(path);

            if (string.IsNullOrEmpty(ext))
            {
                WriteSvgFile(figure, path + SaveFormats.Svg, options);
                return;
            }

            if (ext == SaveFormats.Json)
            {
                path.ReplaceFileWith(figure.ToJson());
                return;
            }

            var transform = TransformRegistry.Get(ext) ?? new RefusingTransform(SaveFormats.Of(ext));
            path.ReplaceFileWith(buffer =>
            {
                if (options is null)
                    transform.Transform(figure, buffer);
                else
                    transform.Transform(figure, buffer, options);
            });
        }
    }

    private static void WriteSvgFile(Figure figure, string path, SaveOptions? options)
    {
        string svg = figure.ToSvg();
        path.ReplaceFileWith(options is null ? svg : svg.WithSaveOptions(options));
    }

    private static string NormalizeExtension(string extension) =>
        extension.StartsWith('.') ? extension.ToLowerInvariant() : $".{extension.ToLowerInvariant()}";
}
