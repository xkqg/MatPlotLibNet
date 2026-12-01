// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using MatPlotLibNet.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace MatPlotLibNet.Analyzers;

/// <summary>Says the refusal of a save (<c>MPL0021</c>, <c>MPL0022</c>) where the call writes the extension and the table of formats
/// (<see cref="SaveFormats"/>) says the program cannot write it: <c>.png</c> or <c>.pdf</c> while the compilation does not reference
/// their writer, <c>MatPlotLibNet.Skia</c> (the save loads a referenced package itself, so referenced is written), and <c>.gif</c>,
/// which no package writes from a figure. A save is a call whose path the library marks as the one it reads the format from
/// (<see cref="FormatFromExtensionAttribute"/>). The extension is read from the end of the path the call writes: a constant, the last
/// text of an interpolation (<c>$"{dir}/chart.png"</c>), the right side of a <c>+</c>, the last argument of <c>Path.Combine</c>. A
/// path held in a variable or made by another method is not judged, and neither is an extension the table does not hold: only a
/// transform registered while the program runs writes one, and the compiler cannot see every place that registers it, so the rule says
/// nothing that the save would not refuse.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SaveFormatAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor NeedsWriter = new(ChartReasons.SaveNeedsSkiaId, "A format whose package the program does not reference",
        ChartReasons.SaveNeedsSkia.Format, "Usage", DiagnosticSeverity.Warning, isEnabledByDefault: true, helpLinkUri: ChartReasons.Page);

    private static readonly DiagnosticDescriptor GifIsAnAnimation = new(ChartReasons.SaveGifNeedsAnimationId, "A figure saved as an animation",
        ChartReasons.SaveGifNeedsAnimation.Format, "Usage", DiagnosticSeverity.Warning, isEnabledByDefault: true, helpLinkUri: ChartReasons.Page);

    /// <summary>The characters a path cannot hold, where a compiler on .NET Framework reads an extension: a text with one is no path.</summary>
    private static readonly char[] NoPath = Path.GetInvalidPathChars();

    /// <summary>The reasons the rows of the table refuse with, <c>MPL0021</c> and <c>MPL0022</c>.</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(NeedsWriter, GifIsAnAnimation);

    /// <summary>Reads every call of a program that references the library (one that does not is not read at all), generated code left
    /// out, on as many threads as the compiler gives, knowing the assemblies the program references.</summary>
    /// <param name="context">Where the analyzer registers what it reads.</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            if (start.Compilation.GetTypeByMetadataName(typeof(FormatFromExtensionAttribute).FullName!) is { } marker)
            {
                var referenced = new HashSet<string>(start.Compilation.ReferencedAssemblyNames.Select(name => name.Name), StringComparer.OrdinalIgnoreCase);
                start.RegisterOperationAction(call => Judge(call, marker, referenced), OperationKind.Invocation);
            }
        });
    }

    private void Judge(OperationAnalysisContext context, INamedTypeSymbol marker, HashSet<string> referenced)
    {
        foreach (var path in ((IInvocationOperation)context.Operation).Arguments)
        {
            if (path.Parameter is not { } parameter || !parameter.GetAttributes().Any(attribute => SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, marker))
                || End(path.Value) is not { } end || end.IndexOfAny(NoPath) >= 0
                || SaveFormats.Row(SaveFormats.ExtensionOf(end)) is not { } format || format.IsWritten(referenced.Contains)) continue;

            var rule = SupportedDiagnostics.First(said => said.Id == format.Refusal.GetValueOrDefault().Id);
            context.ReportDiagnostic(Diagnostic.Create(rule, path.Value.Syntax.GetLocation(), format.RefusalValues()));
        }
    }

    /// <summary>The end of a path the call writes, from which its extension is read; null when the call does not write it.</summary>
    private static string? End(IOperation path) => path switch
    {
        { ConstantValue: { HasValue: true, Value: string constant } } => constant,
        IInterpolatedStringOperation interpolation => interpolation.Parts.Last() is IInterpolatedStringTextOperation text ? text.Text.ConstantValue.Value as string : null,
        IBinaryOperation join => End(join.RightOperand),
        IInvocationOperation combine when combine.TargetMethod.ContainingType.ToDisplayString() + "." + combine.TargetMethod.Name == "System.IO.Path.Combine"
            => End(combine.Arguments.Last().Value),
        _ => null,
    };
}
