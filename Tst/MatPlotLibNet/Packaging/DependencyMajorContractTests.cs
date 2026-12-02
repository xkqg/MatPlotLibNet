// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using System.Xml.Linq;
using MatPlotLibNet.Tests.Rendering;

namespace MatPlotLibNet.Tests.Packaging;

/// <summary>
/// A major version of a dependency is part of the contract of every package whose public surface exposes that
/// dependency's types, or whose own dependants cannot follow it. Such a major does not ride in a minor release: it
/// is pinned, and the reason is written where the pin stands. This file keeps that decision from rotting in three
/// ways: a pin without its reason, a family of packages that moves only in part, and a pin whose premise has
/// quietly stopped being true.
/// </summary>
public class DependencyMajorContractTests
{
    private static readonly string Root = RepositoryRoot.Folder;

    /// <summary>One package reference in one project file, with the facts a pin is judged by.</summary>
    private readonly record struct PackageUse(string Project, string Package, string Version, bool ReasonWritten)
    {
        /// <summary>The major version the reference names, or null for a floating or bracketed version.</summary>
        public int? Major => int.TryParse(Regex.Match(Version, @"^\d+").Value, out var major) ? major : null;
    }

    /// <summary>A major that is held on purpose: the project that holds it, the package, and the major it stays on.</summary>
    private readonly record struct ContractPin(string Project, string Package, int Major);

    private static XElement[] ReferencesIn(XDocument csproj) =>
        [.. csproj.Descendants().Where(n => n.Name.LocalName is "PackageReference" or "PackageVersion")];

    /// <summary>A reference states its reason when a comment heads the run of references it belongs to: walking
    /// backwards from the reference, only other references may lie between it and the comment.</summary>
    private static bool HasReasonAbove(XElement reference)
    {
        foreach (var node in reference.NodesBeforeSelf().Reverse())
        {
            if (node is XComment)
            {
                return true;
            }

            if (node is not XElement { Name.LocalName: "PackageReference" })
            {
                return false;
            }
        }

        return false;
    }

    private static PackageUse[] AllUses() =>
        [.. ReleaseFiles.RepositoryProjects()
            // The props files at the root that projects import carry package references too (the native assets).
            .Concat(RepositoryTree.Files("", "*.props").Where(file => !file.Path.Contains('/', StringComparison.Ordinal)))
            .SelectMany(file => ReferencesIn(file.Text.Xml()).Select(reference => new PackageUse(
                file.Path,
                (string?)reference.Attribute("Include") ?? (string?)reference.Attribute("Update") ?? string.Empty,
                (string?)reference.Attribute("Version") ?? string.Empty,
                HasReasonAbove(reference))))];

    private static XDocument Project(string relativePath) => XDocument.Load(Path.Combine(Root, relativePath));

    private static string[] TargetFrameworks(string relativePath) => ReleaseFiles.TargetFrameworksOf(Project(relativePath));

    /// <summary>The runtime major a target framework names: 10 for <c>net10.0</c> and <c>net10.0-windows10.0.19041.0</c>.</summary>
    private static int RuntimeMajor(string framework) => int.Parse(Regex.Match(framework, @"\d+").Value);

    // ---- the runtime the packages serve -------------------------------------------------------------------------

    [Fact]
    public void EveryPackage_BuildsForTheSupportedRuntimeOnly()
    {
        // .NET 8 and .NET 9 are out of support and .NET 10 is the runtime that is supported. A package that still builds
        // for an older one ships an assembly nobody should run, and holds its dependencies back on the majors that older
        // runtime can load (the pins below were held for net8.0). The frozen package is counted too: it is part of the
        // solution and references the core.
        var older = ReleaseFiles.PackableProjects()
            .SelectMany(p => ReleaseFiles.TargetFrameworksOf(p.Xml).Select(framework => (p.Path, Framework: framework)))
            .Where(t => !t.Framework.StartsWith("net10.0", StringComparison.Ordinal))
            .Select(t => $"{t.Path}: {t.Framework}")
            .ToArray();

        Assert.True(older.Length == 0, "These packages still build for a runtime other than .NET 10: " + string.Join("; ", older));
    }

    // ---- the playground rides the runtime the repository builds on ---------------------------------------------

    [Fact]
    public void ThePlayground_RunsOnTheNewestRuntimeTheCorePackageBuildsFor()
    {
        // The Pages job publishes the playground with the SDK of the runtime the core package builds for. A browser
        // sample has no consumer to keep on an older line, so it follows the newest target, and its two WebAssembly
        // packages must name the same major as its target framework or the publish mixes runtimes.
        const string playground = "Samples/MatPlotLibNet.Playground/MatPlotLibNet.Playground.csproj";
        var newest = TargetFrameworks("Src/MatPlotLibNet/MatPlotLibNet.csproj").OrderByDescending(RuntimeMajor).First();

        Assert.Equal(newest, Assert.Single(TargetFrameworks(playground)));

        var major = Regex.Match(newest, @"\d+").Value + ".";
        var wasm = AllUses().Where(u => u.Project == playground).ToArray();
        Assert.Equal(2, wasm.Length);
        foreach (var use in wasm)
        {
            Assert.True(use.Version.StartsWith(major, StringComparison.Ordinal),
                $"{use.Package} {use.Version} does not follow the playground's target framework {newest}");
        }
    }

    // ---- two majors of one package in one repository are a decision, and say so -------------------------------

    [Fact]
    public void APackageUsedAtTwoMajors_ExplainsItWhereEachReferenceStands()
    {
        var undocumented = AllUses()
            .Where(u => u.Major is not null)
            .GroupBy(u => u.Package, StringComparer.Ordinal)
            .Where(group => group.Select(u => u.Major).Distinct().Count() > 1)
            .SelectMany(group => group)
            .Where(u => !u.ReasonWritten)
            .Select(u => $"{u.Package} {u.Version} in {u.Project}")
            .ToArray();

        Assert.True(undocumented.Length == 0,
            "These references use a package at a major the repository also uses another way, with no comment "
            + "above them saying why the two coexist: " + string.Join("; ", undocumented));
    }

    // ---- a major held back for the packages' consumers --------------------------------------------------------

    /// <summary>The majors held back for consumers. Avalonia.Skia 12 is built on SkiaSharp 3.x and the SkiaSharp family
    /// moves as one; HotChocolate's types appear in the GraphQL package's public constructor; the Uno control derives
    /// from an Uno type, so the Uno major is the package's public contract and a consumer's whole app moves with it; the
    /// analyzer the core package carries is built on the compiler of the oldest SDK the core serves, or that SDK does not load it.</summary>
    private static ContractPin[] Pins() =>
    [
        new(AnalyzerProject, "Microsoft.CodeAnalysis.CSharp", 5),
        new("Src/MatPlotLibNet.Skia/MatPlotLibNet.Skia.csproj", "SkiaSharp", 3),
        new("Src/MatPlotLibNet.Skia/MatPlotLibNet.Skia.csproj", "SkiaSharp.HarfBuzz", 3),
        new("Src/MatPlotLibNet.Avalonia/MatPlotLibNet.Avalonia.csproj", "SkiaSharp", 3),
        new("Src/MatPlotLibNet.Wpf/MatPlotLibNet.Wpf.csproj", "SkiaSharp.Views.WPF", 3),
        new("Src/MatPlotLibNet.WinForms/MatPlotLibNet.WinForms.csproj", "SkiaSharp.Views.WindowsForms", 3),
        new("Src/MatPlotLibNet.Uno/MatPlotLibNet.Uno.csproj", "SkiaSharp.Views.Uno.WinUI", 3),
        new("Src/MatPlotLibNet.Uno/MatPlotLibNet.Uno.csproj", "Uno.WinUI", 5),
        new("Src/MatPlotLibNet.Uno/MatPlotLibNet.Uno.csproj", "Uno.WinUI.Graphics2DSK", 5),
        new("SkiaNativeAssets.props", "SkiaSharp.NativeAssets.Win32", 3),
        new("SkiaNativeAssets.props", "HarfBuzzSharp.NativeAssets.Win32", 8),
        new("Src/MatPlotLibNet.GraphQL/MatPlotLibNet.GraphQL.csproj", "HotChocolate.AspNetCore", 15),
    ];

    [Fact]
    public void AMajorHeldBackForConsumers_IsStillHeldAndStatesItsReason()
    {
        var uses = AllUses();
        var failures = new List<string>();
        foreach (var pin in Pins())
        {
            var use = uses.Where(u => u.Project == pin.Project && u.Package == pin.Package).Cast<PackageUse?>().FirstOrDefault();
            if (use is null)
            {
                failures.Add($"{pin.Package} is no longer referenced by {pin.Project}; drop it from the pin list");
            }
            else if (use.Value.Major != pin.Major)
            {
                failures.Add($"{pin.Package} in {pin.Project} is {use.Value.Version}, not major {pin.Major}");
            }
            else if (!use.Value.ReasonWritten)
            {
                failures.Add($"{pin.Package} in {pin.Project} holds major {pin.Major} with no comment saying why");
            }
        }

        Assert.True(failures.Count == 0, string.Join("; ", failures));
    }

    [Fact]
    public void TheSkiaSharpFamily_MovesAsOne()
    {
        // The managed SkiaSharp packages, the views, the HarfBuzz shaper and the natives are one release line
        // (SkiaSharp 3 goes with HarfBuzzSharp 8, SkiaSharp 4 with HarfBuzzSharp 14). Moving one of them alone
        // restores fine and fails at run time with a missing native or a missing member, so a mixed set is red here.
        var family = AllUses().Where(u => u.Major is not null
            && (u.Package.StartsWith("SkiaSharp", StringComparison.Ordinal)
                || u.Package.StartsWith("HarfBuzzSharp", StringComparison.Ordinal))).ToArray();
        Assert.NotEmpty(family);

        var skia = family.Where(u => u.Package.StartsWith("SkiaSharp", StringComparison.Ordinal)).Select(u => u.Major).Distinct().ToArray();
        var harfBuzz = family.Where(u => u.Package.StartsWith("HarfBuzzSharp", StringComparison.Ordinal)).Select(u => u.Major).Distinct().ToArray();

        Assert.True(skia.Length == 1, "SkiaSharp packages sit on majors " + string.Join(", ", skia));
        Assert.True(harfBuzz.Length == 1, "HarfBuzzSharp packages sit on majors " + string.Join(", ", harfBuzz));

        int expectedHarfBuzz = skia[0] switch { 3 => 8, 4 => 14, _ => -1 };
        Assert.True(harfBuzz[0] == expectedHarfBuzz,
            $"SkiaSharp {skia[0]}.x goes with HarfBuzzSharp {expectedHarfBuzz}.x, but the HarfBuzzSharp packages sit on {harfBuzz[0]}.x");
    }

    [Fact]
    public void TheSkiaSharpMajorPin_HoldsWhileAvaloniaSkiaIsBuiltOnIt()
    {
        // The reason SkiaSharp stays on 3.x: Avalonia.Skia 12 depends on SkiaSharp 3.119, and the family moves as one
        // (TheSkiaSharpFamily_MovesAsOne), so the Avalonia control holds every SkiaSharp package on 3.x. When the
        // Avalonia reference leaves major 12 the premise has to be measured again, and this test says so instead of
        // the pin living on as habit.
        var avalonia = Assert.Single(AllUses(),
            u => u.Project == "Src/MatPlotLibNet.Avalonia/MatPlotLibNet.Avalonia.csproj" && u.Package == "Avalonia.Skia");

        Assert.True(avalonia.Major == 12,
            $"Avalonia.Skia is {avalonia.Version}: measure which SkiaSharp major it is built on and move the SkiaSharp pin with it.");
    }

    private const string AnalyzerProject = "Src/MatPlotLibNet.Analyzers/MatPlotLibNet.Analyzers.csproj";

    /// <summary>The compiler of the first SDK band of each runtime major: the 10.0.1xx band of the .NET 10 SDK compiles with Roslyn 5.0.</summary>
    private static readonly Dictionary<int, string> RoslynOfTheFirstSdkBand = new() { [10] = "5.0.0" };

    [Fact]
    public void TheRoslynPin_IsTheCompilerOfTheOldestSdkTheCorePackageServes()
    {
        // A compiler loads an analyzer only when it is at least the Roslyn the analyzer was built on; an older one skips it with
        // warning CS8032 and the rules say nothing. The analyzer is therefore built on the compiler of the first SDK band of the
        // oldest runtime the core package serves, exactly, and moves only when that runtime does.
        int oldest = TargetFrameworks("Src/MatPlotLibNet/MatPlotLibNet.csproj").Min(RuntimeMajor);
        Assert.True(RoslynOfTheFirstSdkBand.TryGetValue(oldest, out var roslyn),
            $"No compiler version is written for the first SDK band of .NET {oldest}, the oldest runtime the core package serves.");

        var use = Assert.Single(AllUses(), u => u.Project == AnalyzerProject && u.Package == "Microsoft.CodeAnalysis.CSharp");
        Assert.Equal(roslyn, use.Version);
    }
}
