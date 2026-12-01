// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Diagnostics;
using MatPlotLibNet.Tests.Packaging;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace MatPlotLibNet.Tests.Diagnostics;

/// <summary>The marker the analyzer of the core package reads to know which two arguments of a call must be as long as each other: a
/// parameter <c>b</c> of a method or a constructor carries <c>[PairsWith(Partner = nameof(a))]</c> exactly when the body holds <c>b</c> to its
/// parameter <c>a</c> with the one check (<c>b.ThrowIfNotPairedWith(a)</c>, or the check of two lengths on <c>b.Length</c> and
/// <c>a.Length</c>), itself or by handing both on to a parameter marked as pairing with the other. So the analyzer says a mismatch
/// only where the call would be refused, and every call that would refuse one is known to it.</summary>
public sealed class PairsWithAttributeTests
{
    private const string Check = "ThrowIfNotPairedWith";

    [Fact]
    public void AParameterIsMarkedAsPairingWithAnother_ExactlyWhenTheBodyHoldsTheTwoToTheCheck()
    {
        var wrong = new List<string>();
        var cancel = TestContext.Current.CancellationToken;
        foreach (var compilation in SourceCompilation.Packages)
        {
            foreach (var tree in compilation.SyntaxTrees)
            {
                var model = compilation.GetSemanticModel(tree);
                foreach (var declaration in tree.GetRoot(cancel).DescendantNodes().OfType<BaseMethodDeclarationSyntax>()
                    .Where(declaration => declaration is MethodDeclarationSyntax or ConstructorDeclarationSyntax))
                {
                    if (model.GetDeclaredSymbol(declaration, cancel) is not IMethodSymbol method) continue;

                    var marked = method.Parameters.Select(parameter => PartnerOf(parameter) is { } partner ? $"{partner} -> {parameter.Name}" : null)
                        .OfType<string>().ToHashSet(StringComparer.Ordinal);
                    var held = Held(declaration, model, method).ToHashSet(StringComparer.Ordinal);
                    foreach (string pair in marked.Except(held)) wrong.Add($"{tree.FilePath} {method.ToDisplayString()}: marks {pair} and holds no such pair to the check");
                    foreach (string pair in held.Except(marked)) wrong.Add($"{tree.FilePath} {method.ToDisplayString()}: holds {pair} to the check and does not mark it");
                }
            }
        }

        Assert.True(wrong.Count == 0, "[PairsWith] stands where the check is not reached, or is missing where it is:\n" + string.Join("\n", wrong));
    }

    [Fact]
    public void TheCheckAndTheVerbsThatPairBySeveralRoutes_AreFound()
    {
        // The walk above must see the shapes it judges: the check called on two parameters, on two lengths, a pair handed to a marked
        // verb inside a lambda (a figure's Plot), through a chain of builders and to a constructor. A reading that found none of them
        // would pass on any tree.
        var marked = SourceCompilation.Packages.Single(compilation => compilation.AssemblyName == "MatPlotLibNet").SyntaxTrees
            .SelectMany(tree => tree.GetRoot().DescendantNodes().OfType<BaseMethodDeclarationSyntax>()
                .Where(declaration => declaration.ParameterList.Parameters.Any(parameter =>
                    parameter.AttributeLists.SelectMany(list => list.Attributes).Any(attribute => attribute.Name.ToString().EndsWith("PairsWith", StringComparison.Ordinal))))
                .Select(declaration => $"{Path.GetFileNameWithoutExtension(tree.FilePath)}.{(declaration as MethodDeclarationSyntax)?.Identifier.Text ?? "ctor"}"))
            .ToHashSet(StringComparer.Ordinal);

        Assert.Superset(new HashSet<string>(StringComparer.Ordinal)
        {
            "YAxisSlotXYVerbs.Plot", "AxesXYVerbs.Plot", "AxesBuilderXYVerbs.Plot", "FigureBuilderDefaultAxesVerbs.Plot", "YAxisSlotBuilder.Scatter",
            "QuickPlot.Line", "XYAxesExtensions.ConnectedScatter", "AxesThreeDVerbs.Quiver3D", "AxesFieldVerbs.Barbs", "AxesCategoricalVerbs.Gantt",
            "AxesFinancialVerbs.Candlestick", "OhlcvBars.Ohlc", "BarSeries.ctor", "StreamingSeries.AppendPoints",
        }, marked);
    }

    /// <summary>The name of the parameter <paramref name="parameter"/> is marked as pairing with, or null.</summary>
    private static string? PartnerOf(IParameterSymbol parameter) =>
        parameter.GetAttributes().FirstOrDefault(attribute => attribute.AttributeClass?.Name == nameof(PairsWithAttribute))?.NamedArguments
            .SingleOrDefault(argument => argument.Key == nameof(PairsWithAttribute.Partner)).Value.Value as string;

    /// <summary>The pairs <c>a -> b</c> of <paramref name="method"/>'s parameters its body holds to the check: a call of the check on
    /// <c>b</c> (or <c>b.Length</c>) with <c>a</c> (or <c>a.Length</c>), or a call that hands <c>a</c> and <c>b</c> on to parameters
    /// marked as one pairing with the other, anywhere in the body (a lambda included).</summary>
    private static IEnumerable<string> Held(BaseMethodDeclarationSyntax declaration, SemanticModel model, IMethodSymbol method)
    {
        foreach (var invocation in declaration.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (invocation is { Expression: MemberAccessExpressionSyntax { Name.Identifier.Text: Check } check, ArgumentList.Arguments: [var partner, ..] })
            {
                if (ParameterAt(check.Expression, model, method) is { } b && ParameterAt(partner.Expression, model, method) is { } a && !SymbolEqualityComparer.Default.Equals(a, b))
                    yield return $"{a.Name} -> {b.Name}";
                continue;
            }

            if (model.GetOperation(invocation) is IInvocationOperation call)
            {
                foreach (string pair in Handed(call.Arguments, method)) yield return pair;
            }
        }

        foreach (var creation in declaration.DescendantNodes().OfType<BaseObjectCreationExpressionSyntax>())
        {
            if (model.GetOperation(creation) is IObjectCreationOperation made)
            {
                foreach (string pair in Handed(made.Arguments, method)) yield return pair;
            }
        }

        // A constructor that hands its arrays to another of its type (": this(source, target, ...)").
        if (declaration is ConstructorDeclarationSyntax { Initializer: { } initializer } && model.GetOperation(initializer) is IInvocationOperation chained)
        {
            foreach (string pair in Handed(chained.Arguments, method)) yield return pair;
        }
    }

    /// <summary>The pairs a call hands on: an argument of a parameter marked as pairing with a partner, and the argument of that partner,
    /// each a parameter of <paramref name="method"/>.</summary>
    private static IEnumerable<string> Handed(IEnumerable<IArgumentOperation> arguments, IMethodSymbol method)
    {
        var given = arguments.ToList();
        foreach (var argument in given)
        {
            if (argument.Parameter is not { } parameter || PartnerOf(parameter) is not { } partner || Passed(argument.Value, method) is not { } b) continue;
            if (given.FirstOrDefault(other => other.Parameter?.Name == partner) is { } partnerArgument && Passed(partnerArgument.Value, method) is { } a
                && !SymbolEqualityComparer.Default.Equals(a, b))
                yield return $"{a.Name} -> {b.Name}";
        }
    }

    /// <summary>The parameter of <paramref name="method"/> a value is, through the conversions the call makes (an array to a span or a
    /// vector).</summary>
    private static IParameterSymbol? Passed(IOperation value, IMethodSymbol method)
    {
        while (value is IConversionOperation conversion) value = conversion.Operand;
        return value is IParameterReferenceOperation reference && method.Parameters.Contains(reference.Parameter, SymbolEqualityComparer.Default) ? reference.Parameter : null;
    }

    /// <summary>The parameter of <paramref name="method"/> an expression of the check reads: the parameter itself, or its length.</summary>
    private static IParameterSymbol? ParameterAt(ExpressionSyntax expression, SemanticModel model, IMethodSymbol method)
    {
        if (expression is MemberAccessExpressionSyntax { Name.Identifier.Text: "Length" or "Count" } length) expression = length.Expression;
        return model.GetSymbolInfo(expression).Symbol is IParameterSymbol parameter && method.Parameters.Contains(parameter, SymbolEqualityComparer.Default) ? parameter : null;
    }
}
