using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Performance;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class StructEqualityWithoutEquatableAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128399";

    private const string EquatableMetadataName = "System.IEquatable`1";

    private const string ListMetadataName = "System.Collections.Generic.List`1";

    private const string EnumerableMetadataName = "System.Linq.Enumerable";

    private const int ObjectEqualsArity = 2;

    private const int EnumerableContainsArity = 2;

    private static readonly ImmutableHashSet<string> CollectionMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Contains",
        "IndexOf",
        "LastIndexOf",
        "Remove");

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Struct equality uses default ValueType.Equals",
        "Struct '{0}' does not implement IEquatable<{0}>, so equality boxes and reflects; implement IEquatable<{0}>",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "ValueType.Equals boxes both operands, and a struct with padding also allocates FieldInfo[] for the comparison. " +
        "An IEquatable<T> implementation lets equality and collections use the typed comparison without boxing.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            var equatable = start.Compilation.GetTypeByMetadataName(EquatableMetadataName);
            if (equatable is null)
            {
                return;
            }

            var list = start.Compilation.GetTypeByMetadataName(ListMetadataName);
            var enumerable = start.Compilation.GetTypeByMetadataName(EnumerableMetadataName);
            start.RegisterOperationAction(
                operationContext => AnalyzeBinary(operationContext, equatable),
                OperationKind.Binary);
            start.RegisterOperationAction(
                operationContext => AnalyzeInvocation(operationContext, equatable, list, enumerable),
                OperationKind.Invocation);
        });
    }

    private static void AnalyzeBinary(OperationAnalysisContext context, INamedTypeSymbol equatable)
    {
        var binary = (IBinaryOperation)context.Operation;
        if (binary.OperatorKind is not (BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals)
            || binary.LeftOperand.Type is not { } leftType
            || !IsReportableStruct(leftType, equatable)
            || !SymbolEqualityComparer.Default.Equals(leftType, binary.RightOperand.Type))
        {
            return;
        }

        Report(context, binary.Syntax.GetLocation(), leftType);
    }

    private static void AnalyzeInvocation(
        OperationAnalysisContext context,
        INamedTypeSymbol equatable,
        INamedTypeSymbol? list,
        INamedTypeSymbol? enumerable)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (IsInstanceEquals(invocation)
            && invocation.Instance?.Type is { } instanceType
            && IsReportableStruct(instanceType, equatable))
        {
            Report(context, invocation.Syntax.GetLocation(), instanceType);
            return;
        }

        if (IsStaticObjectEquals(invocation, out var left)
            && left is not null
            && IsReportableStruct(left, equatable))
        {
            Report(context, invocation.Syntax.GetLocation(), left);
            return;
        }

        if (invocation.TargetMethod.IsStatic)
        {
            AnalyzeStaticCollection(context, invocation, enumerable, equatable);
            return;
        }

        AnalyzeInstanceCollection(context, invocation, list, equatable);
    }

    private static bool IsInstanceEquals(IInvocationOperation invocation)
    {
        var target = invocation.TargetMethod;
        return !target.IsStatic
               && invocation.Instance is not null
               && string.Equals(target.Name, "Equals", StringComparison.Ordinal)
               && target.Parameters.Length is 1
               && target.Parameters[0].Type.SpecialType is SpecialType.System_Object
               && target.ContainingType is { SpecialType: SpecialType.System_Object or SpecialType.System_ValueType };
    }

    private static bool IsStaticObjectEquals(IInvocationOperation invocation, out ITypeSymbol? left)
    {
        left = null;
        var target = invocation.TargetMethod;
        if (!target.IsStatic
            || !string.Equals(target.Name, "Equals", StringComparison.Ordinal)
            || target.Parameters.Length is not ObjectEqualsArity
            || target.ContainingType.SpecialType is not SpecialType.System_Object
            || invocation.Arguments.Length is not ObjectEqualsArity)
        {
            return false;
        }

        var first = UnwrapConversion(invocation.Arguments[0].Value).Type;
        var second = UnwrapConversion(invocation.Arguments[1].Value).Type;
        if (first is null || !SymbolEqualityComparer.Default.Equals(first, second))
        {
            return false;
        }

        left = first;
        return true;
    }

    private static IOperation UnwrapConversion(IOperation operation)
    {
        while (operation is IConversionOperation { OperatorMethod: null } conversion)
        {
            operation = conversion.Operand;
        }

        return operation;
    }

    private static void AnalyzeInstanceCollection(
        OperationAnalysisContext context,
        IInvocationOperation invocation,
        INamedTypeSymbol? list,
        INamedTypeSymbol equatable)
    {
        if (list is null
            || !CollectionMethods.Contains(invocation.TargetMethod.Name)
            || invocation.Instance?.Type is not INamedTypeSymbol receiver
            || !TypeSymbols.MatchesOriginalDefinition(receiver, list)
            || receiver.TypeArguments.Length is not 1
            || !IsReportableStruct(receiver.TypeArguments[0], equatable))
        {
            return;
        }

        Report(context, invocation.Syntax.GetLocation(), receiver.TypeArguments[0]);
    }

    private static void AnalyzeStaticCollection(
        OperationAnalysisContext context,
        IInvocationOperation invocation,
        INamedTypeSymbol? enumerable,
        INamedTypeSymbol equatable)
    {
        if (enumerable is null
            || !TypeSymbols.Matches(invocation.TargetMethod.ContainingType, enumerable)
            || !string.Equals(invocation.TargetMethod.Name, "Contains", StringComparison.Ordinal)
            || invocation.TargetMethod.Parameters.Length is not EnumerableContainsArity
            || invocation.TargetMethod.TypeArguments.Length is not 1
            || !IsReportableStruct(invocation.TargetMethod.TypeArguments[0], equatable))
        {
            return;
        }

        Report(context, invocation.Syntax.GetLocation(), invocation.TargetMethod.TypeArguments[0]);
    }

    private static void Report(OperationAnalysisContext context, Location location, ITypeSymbol type)
    {
        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            location,
            type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
    }

    private static bool IsReportableStruct(ITypeSymbol? type, INamedTypeSymbol equatable)
    {
        if (type is not INamedTypeSymbol named
            || named.TypeKind is not TypeKind.Struct
            || named.IsTupleType
            || named.IsRecord
            || named.DeclaringSyntaxReferences.Length is 0)
        {
            return false;
        }

        foreach (var implemented in named.AllInterfaces)
        {
            if (SymbolEqualityComparer.Default.Equals(implemented.OriginalDefinition, equatable)
                && implemented.TypeArguments.Length is 1
                && SymbolEqualityComparer.Default.Equals(implemented.TypeArguments[0], named))
            {
                return false;
            }
        }

        return true;
    }
}
