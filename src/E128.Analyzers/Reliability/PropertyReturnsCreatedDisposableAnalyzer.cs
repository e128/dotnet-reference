using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128352: Reports an instance property getter whose every return creates a new disposable.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PropertyReturnsCreatedDisposableAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128352";

    private const string DisposableTypeName = "System.IDisposable";

    private const string AsyncDisposableTypeName = "System.IAsyncDisposable";

    private const string FileTypeName = "System.IO.File";

    private static readonly ImmutableHashSet<string> FileFactoryNames = ImmutableHashSet.Create(
        StringComparer.Ordinal, "Open", "OpenRead", "OpenWrite", "OpenText", "Create", "CreateText", "AppendText");

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Property returns a created disposable",
        "Return a stored value or make this a method, because each read of the property creates a disposable that the caller must release",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "Callers read a property as cheap state and rarely dispose the result. A getter that creates a disposable value on each read leaks one value per read.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(OnCompilationStart);
    }

    private static void OnCompilationStart(CompilationStartAnalysisContext context)
    {
        var disposable = context.Compilation.GetTypeByMetadataName(DisposableTypeName);
        var asyncDisposable = context.Compilation.GetTypeByMetadataName(AsyncDisposableTypeName);
        if (disposable is null && asyncDisposable is null)
        {
            return;
        }

        var file = context.Compilation.GetTypeByMetadataName(FileTypeName);
        context.RegisterOperationBlockAction(
            blockContext => AnalyzeGetter(blockContext, disposable, asyncDisposable, file));
    }

    private static void AnalyzeGetter(
        OperationBlockAnalysisContext context,
        INamedTypeSymbol? disposable,
        INamedTypeSymbol? asyncDisposable,
        INamedTypeSymbol? file)
    {
        if (context.OwningSymbol is not IMethodSymbol
            {
                MethodKind: MethodKind.PropertyGet,
                IsStatic: false,
                AssociatedSymbol: IPropertySymbol { IsIndexer: false },
            })
        {
            return;
        }

        foreach (var root in context.OperationBlocks)
        {
            var returns = Returns(root);
            if (returns.Count is 0)
            {
                continue;
            }

            var values = new List<IOperation>();
            foreach (var returned in returns)
            {
                if (returned.ReturnedValue is not { } value
                    || !IsCreation(value, disposable, asyncDisposable, file)
                    || UnwrapConversions(value).Type?.IsReferenceType is not true)
                {
                    return;
                }

                values.Add(value);
            }

            foreach (var value in values)
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule, value.Syntax.GetLocation()));
            }
        }
    }

    private static List<IReturnOperation> Returns(IOperation root)
    {
        var returns = new List<IReturnOperation>();
        foreach (var descendant in root.DescendantsAndSelf())
        {
            if (descendant is IReturnOperation { Kind: OperationKind.Return } returned
                && !IsInNestedFunction(returned, root))
            {
                returns.Add(returned);
            }
        }

        return returns;
    }

    private static bool IsInNestedFunction(IOperation operation, IOperation root)
    {
        for (var current = operation.Parent; current is not null && current != root; current = current.Parent)
        {
            if (current is IAnonymousFunctionOperation or ILocalFunctionOperation)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsCreation(
        IOperation value,
        INamedTypeSymbol? disposable,
        INamedTypeSymbol? asyncDisposable,
        INamedTypeSymbol? file)
    {
        return UnwrapConversions(value) switch
        {
            IObjectCreationOperation { Type: { } type } =>
                DisposableTypes.IsDisposable(type, disposable, asyncDisposable),
            IInvocationOperation call =>
                IsFileFactory(call.TargetMethod, file)
                && call.Type is { } invokedType
                && DisposableTypes.IsDisposable(invokedType, disposable, asyncDisposable),
            _ => false,
        };
    }

    private static bool IsFileFactory(IMethodSymbol method, INamedTypeSymbol? file)
    {
        return file is not null
            && SymbolEqualityComparer.Default.Equals(method.ContainingType, file)
            && FileFactoryNames.Contains(method.Name);
    }

    private static IOperation UnwrapConversions(IOperation operation)
    {
        var current = operation;
        while (true)
        {
            switch (current)
            {
                case IConversionOperation { OperatorMethod: null } conversion
                    when conversion.Conversion.IsIdentity || conversion.Conversion.IsReference:
                    current = conversion.Operand;
                    break;
                case IParenthesizedOperation parenthesized:
                    current = parenthesized.Operand;
                    break;
                default:
                    return current;
            }
        }
    }
}
