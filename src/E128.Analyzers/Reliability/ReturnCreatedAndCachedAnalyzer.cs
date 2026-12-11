using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using E128.Analyzers.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128355: Flags a member that returns both a created disposable and a cached disposable.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ReturnCreatedAndCachedAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128355";

    private static readonly ImmutableHashSet<string> FileFactoryNames = ImmutableHashSet.Create(
        StringComparer.Ordinal, "Open", "OpenRead", "OpenWrite", "OpenText", "Create", "CreateText", "AppendText");

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Member returns a created and a cached disposable",
        "Return either a created value or a stored value, because the caller cannot tell whether to dispose the result",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A caller must dispose a created value and must not dispose a value that the instance keeps. A method that returns either one leaves the caller no safe choice.");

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
            if (XunitTestHelper.IsTestCompilation(start.Compilation, start.CancellationToken))
            {
                return;
            }

            var disposable = start.Compilation.GetTypeByMetadataName("System.IDisposable");
            if (disposable is null)
            {
                return;
            }

            var file = start.Compilation.GetTypeByMetadataName("System.IO.File");
            start.RegisterOperationBlockAction(block => AnalyzeMethod(block, disposable, file));
        });
    }

    private static void AnalyzeMethod(
        OperationBlockAnalysisContext context, INamedTypeSymbol disposable, INamedTypeSymbol? file)
    {
        if (context.OwningSymbol is not IMethodSymbol
            {
                MethodKind: MethodKind.Ordinary,
                IsStatic: false,
                IsAsync: false,
            } method
            || method.ContainingType is not { } type
            || !DisposableTypes.IsDisposable(method.ReturnType, disposable, null))
        {
            return;
        }

        foreach (var operation in context.OperationBlocks)
        {
            var block = operation is IMethodBodyOperation body
                ? body.BlockBody ?? body.ExpressionBody
                : operation as IBlockOperation;
            if (block is null || !ReturnsMixedValues(block, type, disposable, file))
            {
                continue;
            }

            ReportInTree(context, operation, method);
            return;
        }
    }

    private static void ReportInTree(
        OperationBlockAnalysisContext context,
        IOperation operation,
        IMethodSymbol method)
    {
        var location = method.Locations.FirstOrDefault(
            candidate => candidate.SourceTree == operation.Syntax.SyntaxTree);
        if (location is null)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, location));
    }

    private const int MixedLeafCount = 2;

    private static bool ReturnsMixedValues(
        IBlockOperation block, INamedTypeSymbol type,
        INamedTypeSymbol disposable, INamedTypeSymbol? file)
    {
        if (block.Operations.Length is 1
            && block.Operations[0] is IReturnOperation { ReturnedValue: { } value })
        {
            var leaves = new List<IOperation>();
            CollectLeaves(value, leaves);
            return leaves.Count is MixedLeafCount
                && Mixes(leaves[0], leaves[1], type, disposable, file);
        }

        return block.Operations.Length is MixedLeafCount
               && block.Operations[0] is IConditionalOperation
               {
                   Condition.ConstantValue.HasValue: false,
                   WhenTrue: { } consequent,
                   WhenFalse: null,
               }
               && block.Operations[1] is IReturnOperation { ReturnedValue: { } second }
               && ReturnedValue(consequent) is { } first
               && Mixes(first, second, type, disposable, file);
    }

    private static IOperation? ReturnedValue(IOperation operation)
    {
        return operation switch
        {
            IReturnOperation returned => returned.ReturnedValue,
            IBlockOperation { Operations.Length: 1 } block
                when block.Operations[0] is IReturnOperation returned => returned.ReturnedValue,
            _ => null,
        };
    }

    private static bool Mixes(
        IOperation first, IOperation second, INamedTypeSymbol type,
        INamedTypeSymbol disposable, INamedTypeSymbol? file)
    {
        var left = UnwrapConversion(first);
        var right = UnwrapConversion(second);
        return (IsCreation(left, disposable, file) && IsCached(right, type) && IsDisposableValue(right, disposable))
               || (IsCreation(right, disposable, file) && IsCached(left, type) && IsDisposableValue(left, disposable));
    }

    private static bool IsCached(IOperation leaf, INamedTypeSymbol type)
    {
        return leaf switch
        {
            IFieldReferenceOperation { Field.IsStatic: false } field => IsThis(field.Instance),
            IParameterReferenceOperation parameter => IsConstructorParameter(parameter, type),
            _ => false,
        };
    }

    private static bool IsCreation(
        IOperation value, INamedTypeSymbol disposable, INamedTypeSymbol? file)
    {
        return UnwrapConversion(value) switch
        {
            IObjectCreationOperation creation => creation.Type is { } created
                && DisposableTypes.IsDisposable(created, disposable, null),
            IInvocationOperation call => IsFileFactory(call, file)
                && call.Type is { } type
                && DisposableTypes.IsDisposable(type, disposable, null),
            _ => false,
        };
    }

    private static bool IsFileFactory(IInvocationOperation call, INamedTypeSymbol? file)
    {
        return file is not null
               && SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType, file)
               && FileFactoryNames.Contains(call.TargetMethod.Name);
    }

    private static bool IsDisposableValue(IOperation operation, INamedTypeSymbol disposable)
    {
        return operation.Type is { } type && DisposableTypes.IsDisposable(type, disposable, null);
    }

    private static bool IsThis(IOperation? operation)
    {
        return operation is not null && UnwrapConversion(operation) is IInstanceReferenceOperation
        {
            ReferenceKind: InstanceReferenceKind.ContainingTypeInstance,
        };
    }

    private static bool IsConstructorParameter(IOperation operation, INamedTypeSymbol type)
    {
        return UnwrapConversion(operation) is IParameterReferenceOperation
        {
            Parameter:
            {
                RefKind: RefKind.None,
                ContainingSymbol: IMethodSymbol { MethodKind: MethodKind.Constructor } constructor,
            },
        }
               && SymbolEqualityComparer.Default.Equals(constructor.ContainingType, type);
    }

    private static void CollectLeaves(IOperation value, List<IOperation> leaves)
    {
        var unwrapped = UnwrapConversion(value);
        switch (unwrapped)
        {
            case ICoalesceOperation coalesce:
                CollectLeaves(coalesce.Value, leaves);
                CollectLeaves(coalesce.WhenNull, leaves);
                break;
            case IConditionalOperation { WhenFalse: { } whenFalse, IsRef: false } conditional:
                if (conditional.Condition.ConstantValue is { HasValue: true, Value: bool condition })
                {
                    CollectLeaves(condition ? conditional.WhenTrue : whenFalse, leaves);
                    break;
                }

                CollectLeaves(conditional.WhenTrue, leaves);
                CollectLeaves(whenFalse, leaves);
                break;
            default:
                leaves.Add(unwrapped);
                break;
        }
    }

    private static IOperation UnwrapConversion(IOperation operation)
    {
        var current = operation;
        while (true)
        {
            switch (current)
            {
                case IConversionOperation { OperatorMethod: null } conversion
                    when conversion.Conversion.IsIdentity || conversion.Conversion.IsReference:
                    current = conversion.Operand;
                    continue;
                case IParenthesizedOperation parenthesized:
                    current = parenthesized.Operand;
                    continue;
                default:
                    return current;
            }
        }
    }
}
