// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Runtime.CompilerServices;
using MatPlotLibNet.Diagnostics;
using MatPlotLibNet.Models;

namespace MatPlotLibNet.Transforms;

/// <summary>The transform that stands for a format of the table (<see cref="SaveFormats"/>) whose exporter is not registered: so that
/// <c>Figure.Save("chart.png")</c> writes a PNG when the program references <c>MatPlotLibNet.Skia</c>, and says what is missing when
/// it does not, instead of writing an SVG document under a raster name. A package registers its exporters from its module
/// initializer, which runs only once something of the package is used, so a program that references it and only calls
/// <c>Save</c> would never have them: the first save in a format another package writes looks for that package by its name, once,
/// and when it is found its initializer has registered its exporter over this transform, which the save then writes through. A
/// format nothing writes from a figure (<c>.gif</c>, which is an animation, and every extension the table does not hold) is refused
/// at once. It refuses before it writes anything, so <c>Save</c> never opens the file and a file that was already there survives.</summary>
/// <remarks>"Found" is "referenced": the name is resolved the way the runtime resolves a reference (the application's
/// <c>.deps.json</c>, or the folder beside it), so a package the program references is found and one it does not is not, which is
/// what the core package's analyzer reads from the compilation. Trimming can remove an assembly nothing in the program uses, and a
/// load by name does not count as a use: a program that is published trimmed (or ahead of time) keeps <c>MatPlotLibNet.Skia</c> by
/// using a member of it (<c>figure.ToPng()</c>) or by naming it as a <c>TrimmerRootAssembly</c>. The library itself sets neither
/// <c>IsTrimmable</c> nor <c>IsAotCompatible</c>.</remarks>
internal sealed class RefusingTransform : IFigureTransform
{
    private readonly SaveFormat _format;

    /// <summary>Whether the format's writer is there, loaded with its module initializer run: looked for at the first save, and the
    /// same answer, from any thread, at every later one.</summary>
    private readonly Lazy<bool> _writerFound;

    /// <summary>The transform of <paramref name="format"/>, whose writer <paramref name="loadWriter"/> looks for.</summary>
    /// <param name="format">The format it stands for: its extension, its writer and the reason it is refused.</param>
    /// <param name="loadWriter">Looks for the package of the name it is given, loads it and runs its module initializer; tells
    /// whether it found it. Called at most once, and never for a format without a writer.</param>
    internal RefusingTransform(SaveFormat format, Func<string, bool> loadWriter)
    {
        _format = format;
        _writerFound = new(() => format.IsWritten(loadWriter));
    }

    /// <summary>The transform of <paramref name="format"/>, looking for its writer among the references of this program
    /// (<see cref="LoadReferenced"/>).</summary>
    /// <param name="format">The format it stands for.</param>
    internal RefusingTransform(SaveFormat format) : this(format, LoadReferenced) { }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">The format's writer is not referenced, or there is none: the message names the
    /// package or the call that writes the format, and its help link the reason's id.</exception>
    public void Transform(Figure figure, Stream output) => Writer().Transform(figure, output);

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">As <see cref="Transform(Figure, Stream)"/>.</exception>
    public void Transform(Figure figure, Stream output, SaveOptions options) => Writer().Transform(figure, output, options);

    /// <summary>Loads the assembly <paramref name="package"/> names as the program's own reference to it would, and runs its module
    /// initializer (a load alone does not: the runtime runs it before the first use of something of the assembly).</summary>
    /// <param name="package">The assembly name (<c>MatPlotLibNet.Skia</c>).</param>
    /// <returns><see langword="true"/> when the program references it; <see langword="false"/> when no assembly of that name is
    /// there. An assembly that is there and cannot be loaded throws what the runtime throws, which names the file.</returns>
    internal static bool LoadReferenced(string package)
    {
        Assembly assembly;
        try
        {
            assembly = Assembly.Load(new AssemblyName(package));
        }
        catch (FileNotFoundException)
        {
            return false;
        }

        RuntimeHelpers.RunModuleConstructor(assembly.ManifestModule.ModuleHandle);
        return true;
    }

    /// <summary>The exporter the format's package registered over this transform once it is loaded; refused when it has no
    /// package, the package is not referenced, or it registered nothing for the format.</summary>
    private IFigureTransform Writer() =>
        _writerFound.Value && FigureExtensions.TransformFor(_format.Extension) is { } registered && !ReferenceEquals(registered, this)
            ? registered
            : throw _format.Refusal.GetValueOrDefault().Refusal(_format.RefusalValues());
}
