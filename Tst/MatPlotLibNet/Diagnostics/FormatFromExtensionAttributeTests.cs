// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Diagnostics;
using MatPlotLibNet.Tests.Packaging;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace MatPlotLibNet.Tests.Diagnostics;

/// <summary>The marker the analyzer of the core package reads to know which path of a call picks the format a figure is saved in: a
/// parameter carries <c>[FormatFromExtension]</c> exactly when the body reads the format from its extension
/// (<c>SaveFormats.ExtensionOf</c>), or hands it on to a parameter that carries the marker. So the analyzer judges a path only where a
/// save reads its format from it, and every save that does is known to it.</summary>
public sealed class FormatFromExtensionAttributeTests
{
    [Fact]
    public void AParameterIsMarked_ExactlyWhenTheBodyReadsTheFormatFromItsExtension_OrHandsItToAMarkedParameter()
    {
        var wrong = new List<string>();
        foreach (var (method, declaration, model) in Methods())
        {
            var marked = method.Parameters.Where(Marked).Select(parameter => parameter.Name).ToHashSet(StringComparer.Ordinal);
            var read = Read(declaration, model, method).ToHashSet(StringComparer.Ordinal);
            foreach (string name in marked.Except(read)) wrong.Add($"{method.ToDisplayString()}: marks {name}, whose extension it never reads");
            foreach (string name in read.Except(marked)) wrong.Add($"{method.ToDisplayString()}: reads the format from {name} and does not mark it");
        }

        Assert.True(wrong.Count == 0, "[FormatFromExtension] stands where no format is read, or is missing where one is:\n" + string.Join("\n", wrong));
    }

    [Fact]
    public void TheSavesThatReadTheFormatFromThePath_AreFound()
    {
        // The walk above must see the shapes it judges: the save that reads the extension, and the two that hand the path on to it
        // through an extension member. A reading that found none would pass on any tree.
        var marked = Methods().Where(found => found.Method.Parameters.Any(Marked))
            .Select(found => $"{found.Declaration.Ancestors().OfType<ClassDeclarationSyntax>().First().Identifier.Text}.{found.Method.Name}")
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(new HashSet<string>(StringComparer.Ordinal) { "FigureExtensions.Save", "FigureBuilderExportVerbs.Save", "MosaicFigureBuilder.Save" }, marked);
    }

    /// <summary>Every method of every package, with its declaration and the model that reads it.</summary>
    private static IEnumerable<(IMethodSymbol Method, MethodDeclarationSyntax Declaration, SemanticModel Model)> Methods()
    {
        var cancel = TestContext.Current.CancellationToken;
        foreach (var compilation in SourceCompilation.Packages)
        {
            foreach (var tree in compilation.SyntaxTrees)
            {
                var model = compilation.GetSemanticModel(tree);
                foreach (var declaration in tree.GetRoot(cancel).DescendantNodes().OfType<MethodDeclarationSyntax>())
                {
                    if (model.GetDeclaredSymbol(declaration, cancel) is IMethodSymbol method) yield return (method, declaration, model);
                }
            }
        }
    }

    private static bool Marked(IParameterSymbol parameter) =>
        parameter.GetAttributes().Any(attribute => attribute.AttributeClass?.Name == nameof(FormatFromExtensionAttribute));

    /// <summary>The parameters of <paramref name="method"/> whose extension the body reads the format from: the argument of
    /// <c>SaveFormats.ExtensionOf</c>, or the argument of a marked parameter of a call.</summary>
    private static IEnumerable<string> Read(MethodDeclarationSyntax declaration, SemanticModel model, IMethodSymbol method)
    {
        foreach (var invocation in declaration.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (model.GetOperation(invocation) is not IInvocationOperation call) continue;
            bool readsTheExtension = call.TargetMethod is { Name: nameof(SaveFormats.ExtensionOf), ContainingType.Name: nameof(SaveFormats) };
            foreach (var argument in call.Arguments)
            {
                if ((readsTheExtension || argument.Parameter is { } parameter && Marked(parameter))
                    && argument.Value is IParameterReferenceOperation reference && method.Parameters.Contains(reference.Parameter, SymbolEqualityComparer.Default))
                    yield return reference.Parameter.Name;
            }
        }
    }
}
