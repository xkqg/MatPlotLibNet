// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Linq;
using MatPlotLibNet.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace MatPlotLibNet.Analyzers;

/// <summary>Says <c>MPL0028</c> (<see cref="ChartReasons.ArraysDoNotPair"/>) where a call would be refused for two arrays that pair
/// value by value and have different lengths: a call of a method or a constructor whose parameter the library marks as pairing with
/// another (<see cref="PairsWithAttribute"/>), where the call writes the length of both arrays and the two differ. A length is written
/// by a collection expression whose every element is a value (<c>[1.0, 2, 3]</c>; one with a spread, <c>[.. other]</c>, is not), by
/// an array created with its elements (<c>new double[] { 1, 2 }</c>, <c>new[] { 1.0, 2.0 }</c>) and by an array created with a size
/// that is an <c>int</c> constant (<c>new double[3]</c>, <c>new double[n]</c> for a <c>const int n</c>), also where the call turns it
/// into a span or a vector. An array held in a variable, made by a method or sized at run time is not judged, so the rule says nothing
/// that the call would not refuse.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PairedArraysAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor Rule = new(ChartReasons.ArraysDoNotPairId, "Two arrays that pair differ in length",
        ChartReasons.ArraysDoNotPair.Format, "Usage", DiagnosticSeverity.Warning, isEnabledByDefault: true, helpLinkUri: ChartReasons.Page);

    /// <summary>The one rule this analyzer says, <c>MPL0028</c>.</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(Rule);

    /// <summary>Reads every call and every construction of a program that references the library (one that does not is not read at
    /// all), generated code left out, on as many threads as the compiler gives.</summary>
    /// <param name="context">Where the analyzer registers what it reads.</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            if (start.Compilation.GetTypeByMetadataName(typeof(PairsWithAttribute).FullName!) is { } marker)
            {
                start.RegisterOperationAction(call => Judge(call, ((IInvocationOperation)call.Operation).Arguments, marker), OperationKind.Invocation);
                start.RegisterOperationAction(made => Judge(made, ((IObjectCreationOperation)made.Operation).Arguments, marker), OperationKind.ObjectCreation);
            }
        });
    }

    private static void Judge(OperationAnalysisContext context, ImmutableArray<IArgumentOperation> arguments, INamedTypeSymbol marker)
    {
        foreach (var array in arguments)
        {
            if (array.Parameter is not { } parameter || PartnerOf(parameter, marker) is not { } partner || LengthWritten(array.Value) is not int length) continue;

            var other = arguments.First(argument => argument.Parameter!.Name == partner);
            if (LengthWritten(other.Value) is int partnerLength && partnerLength != length)
                context.ReportDiagnostic(Diagnostic.Create(Rule, array.Value.Syntax.GetLocation(), partner, partnerLength, parameter.Name, length));
        }
    }

    /// <summary>The name of the parameter <paramref name="parameter"/> is marked as pairing with, or null when it is not marked.</summary>
    private static string? PartnerOf(IParameterSymbol parameter, INamedTypeSymbol marker) => parameter.GetAttributes()
        .Where(attribute => SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, marker))
        .SelectMany(attribute => attribute.NamedArguments)
        .Select(argument => argument.Value.Value as string)
        .FirstOrDefault();

    /// <summary>The length the call writes for an array, through the conversion it makes of it (to a span, to a vector), or null when
    /// it writes none.</summary>
    private static int? LengthWritten(IOperation array)
    {
        while (array is IConversionOperation conversion) array = conversion.Operand;
        return array.Syntax switch
        {
            CollectionExpressionSyntax collection => collection.Elements.All(element => element is ExpressionElementSyntax) ? collection.Elements.Count : null,
            _ => array is IArrayCreationOperation creation && creation.DimensionSizes[0].ConstantValue is { HasValue: true, Value: int length } ? length : null,
        };
    }
}
