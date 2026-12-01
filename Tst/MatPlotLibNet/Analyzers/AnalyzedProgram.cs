// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using MatPlotLibNet.Tests.Packaging;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace MatPlotLibNet.Tests.Analyzers;

/// <summary>A program a rule of the core package's analyzer reads: a body of statements compiled the way a project that references the
/// package compiles it (against the core assembly as it was built, in the language of today or an older one), then handed to the
/// rule. The tests of every rule read their programs here.</summary>
internal static class AnalyzedProgram
{
    private static readonly MetadataReference Core = MetadataReference.CreateFromFile(typeof(Plt).Assembly.Location);

    /// <summary>The framework and the core assembly: what a program that references the package compiles against.</summary>
    internal static ImmutableArray<MetadataReference> Library { get; } = [.. SourceCompilation.Framework, Core];

    /// <summary>What <paramref name="analyzer"/> says of <paramref name="statements"/>, the body of a program that compiles without an
    /// error, against <paramref name="references"/> (<see cref="Library"/> by default; a program compiled without the core assembly
    /// names none of its namespaces).</summary>
    internal static ImmutableArray<Diagnostic> Said(DiagnosticAnalyzer analyzer, string statements, LanguageVersion language,
        IEnumerable<MetadataReference>? references = null)
    {
        var against = (references ?? Library).ToList();
        var program = new SourceFile("Program.cs",
            (against.Contains(Core) ? "using MatPlotLibNet; using MatPlotLibNet.Models;\n" : "")
            + "static class Program\n{\n    static void Main()\n    {\n        " + statements + "\n    }\n"
            + "    static void Mine(double[] x, double[] y) { }\n"
            + "    static void Many(__arglist) { }\n}\n");
        var compilation = SourceCompilation.Create("Program", [program], against, language);
        Assert.Empty(compilation.GetDiagnostics(TestContext.Current.CancellationToken).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));

        return compilation.WithAnalyzers([analyzer])
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken).GetAwaiter().GetResult();
    }

    /// <summary>The text of the program a diagnostic is said at.</summary>
    internal static string At(Diagnostic said) =>
        said.Location.SourceTree!.GetText(TestContext.Current.CancellationToken).ToString(said.Location.SourceSpan);
}
