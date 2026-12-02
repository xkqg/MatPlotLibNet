// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using MatPlotLibNet.Tests.Rendering;

namespace MatPlotLibNet.Tests.Packaging;

/// <summary>The files and projects of the repository a release test reads, and the list of the packages a release carries: the reads the version, the
/// packaging and the document tests share, so none of them keeps a copy.</summary>
internal static class ReleaseFiles
{
    internal static readonly string Root = RepositoryRoot.Folder;

    internal static string Read(params string[] parts) => File.ReadAllText(Path.Combine([Root, .. parts]));

    /// <summary>Every packable project under Src/ — the ones that become a NuGet package.</summary>
    internal static (string Path, XDocument Xml)[] PackableProjects() =>
        [.. RepositoryTree.Files("Src", "*.csproj")
            .Select(file => (Path: file.Path, Xml: file.Text.Xml()))
            .Where(p => p.Xml.Descendants("PackageId").Any())
            .OrderBy(p => p.Path, StringComparer.Ordinal)];

    /// <summary>The target frameworks a project builds for, from its <c>TargetFramework</c> or its <c>TargetFrameworks</c>.</summary>
    internal static string[] TargetFrameworksOf(XDocument csproj) =>
        csproj.Descendants().First(n => n.Name.LocalName is "TargetFramework" or "TargetFrameworks").Value
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    internal static string VersionOf(XDocument csproj) =>
        csproj.Descendants("Version").FirstOrDefault()?.Value.Trim()
        ?? throw new InvalidOperationException("no <Version>");

    // ---- packages that are finished, and say so ---------------------------------------------------------------

    /// <summary>Packages that are deliberately standing still: they keep the version they were last released at,
    /// nothing builds them, nothing publishes them, and nothing measures them. A frozen package is not a forgotten
    /// one, and the difference has to be written down or six months from now nobody can tell them apart — which is
    /// why every test that would otherwise go red for a frozen package reads this list and says the reason.</summary>
    internal static readonly IReadOnlyDictionary<string, string> Frozen = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Src/MatPlotLibNet.Notebooks/MatPlotLibNet.Notebooks.csproj"] =
            "it renders into Polyglot Notebooks, whose runtime Microsoft has ended; MatPlotLibNet.Verso is the successor",
    };

    internal static (string Path, XDocument Xml)[] LivePackages() =>
        [.. PackableProjects().Where(p => !Frozen.ContainsKey(p.Path))];

    // ---- packages that are new, and packages that hold no code ---------------------------------------------------

    /// <summary>Packages whose first release is the one being made, with that version and the reason. The pack of every other
    /// package is compared with the previous release on nuget.org; a package that never had one fails at restore (NU1101: the
    /// baseline download finds no package of that id), so it skips the baseline, and only the baseline, for its first release.
    /// A row lives one release: once the version moves past it, the package has a release to compare with and the row goes.</summary>
    internal static readonly IReadOnlyDictionary<string, NewPackage> FirstRelease = new Dictionary<string, NewPackage>(StringComparer.Ordinal)
    {
        ["Src/MatPlotLibNet.Templates/MatPlotLibNet.Templates.csproj"] =
            new("1.32.0", "the project templates are a package of their own for the first time; nuget.org holds no earlier release of the id"),
        ["Src/MatPlotLibNet.WinForms/MatPlotLibNet.WinForms.csproj"] =
            new("1.32.0", "the Windows Forms control is a package of its own for the first time; nuget.org holds no earlier release of the id"),
        ["Src/MatPlotLibNet.Web/MatPlotLibNet.Web.csproj"] =
            new("1.32.0", "the web package is one id for the core, the ASP.NET Core services and the Blazor components for the first time; nuget.org holds no earlier release of the id"),
    };

    /// <summary>Packages that carry no assembly, with the reason: what they ship is files (the projects of a template package) or a
    /// dependency group (the web package), so there is no lib/ folder, no class for the coverage gate to measure and no API for the API site or a baseline to compare.</summary>
    internal static readonly IReadOnlyDictionary<string, string> ContentOnly = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Src/MatPlotLibNet.Templates/MatPlotLibNet.Templates.csproj"] =
            "it ships the projects dotnet new writes out, under content/; a template package carries no assembly of its own",
        ["Src/MatPlotLibNet.Web/MatPlotLibNet.Web.csproj"] =
            "it is one id for three packages it depends on, with no code of its own; a dependency-only package carries no assembly",
    };

    // ---- the projects a box without a workload can build ---------------------------------------------------------

    /// <summary>Projects of the solution that cannot be built without a workload, with the reason. <c>dotnet build</c> of the whole solution
    /// stops on such a project at NETSDK1147 before it compiles any other, so a filter on that one error reads a tree with errors as clean;
    /// the workload-free solution filter holds every other project of the solution.</summary>
    internal static readonly IReadOnlyDictionary<string, string> NeedsWorkload = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Src/MatPlotLibNet.Maui/MatPlotLibNet.Maui.csproj"] =
            "its target frameworks are android, ios and maccatalyst, which need the maui workload; the windows-heads job of ci.yml builds it",
    };

    internal const string WorkloadFreeFilter = "MatPlotLibNet.NoMaui.slnf";

    /// <summary>Every project a solution filter carries, as repo-relative paths with forward slashes.</summary>
    internal static string[] FilterProjects(string filter)
    {
        using var doc = JsonDocument.Parse(Read(filter));
        return [.. doc.RootElement.GetProperty("solution").GetProperty("projects")
            .EnumerateArray().Select(p => p.GetString()!.Replace('\\', '/'))];
    }

    /// <summary>Every project the solution holds, as repo-relative paths with forward slashes.</summary>
    internal static string[] SolutionProjects() =>
        [.. Read("MatPlotLibNet.slnx").Xml().Descendants("Project")
            .Select(p => p.Attribute("Path")!.Value.Replace('\\', '/'))];

    // ---- A package version written once: SourceLink, System.Numerics.Tensors ------------------------------------

    /// <summary>Every project file the repository builds: the packages, their suites, the samples and the benchmarks.</summary>
    internal static SourceFile[] RepositoryProjects() =>
        [.. new[] { "Src", "Tst", "Samples", "Benchmarks" }
            .SelectMany(folder => RepositoryTree.Files(folder, "*.csproj"))
            .OrderBy(file => file.Path, StringComparer.Ordinal)];
}

/// <summary>A package released for the first time.</summary>
/// <param name="Version">The release it first ships in.</param>
/// <param name="Reason">Why it is new, in a sentence.</param>
internal readonly record struct NewPackage(string Version, string Reason);
