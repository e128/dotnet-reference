using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128353: Reports a created disposable returned from a function whose declared type is object
///     or dynamic.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ReturnTypeIndicatesDisposalAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128353";

    private const string DisposableTypeName = "System.IDisposable";

    private const string AsyncDisposableTypeName = "System.IAsyncDisposable";

    private const string FileTypeName = "System.IO.File";

    private static readonly ImmutableHashSet<string> FileFactoryNames = ImmutableHashSet.Create(
        StringComparer.Ordinal, "Open", "OpenRead", "OpenWrite", "OpenText", "Create", "CreateText", "AppendText");

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Return type does not indicate disposal",
        "Declare a disposable return type, because a caller that receives an object does not know it must dispose the value",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A member that returns a created disposable value as object or dynamic hides the ownership transfer. Return IDisposable or the concrete type so callers dispose the value.");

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
        context.RegisterOperationAction(
            operationContext => AnalyzeReturn(operationContext, disposable, asyncDisposable, file),
            OperationKind.Return);
    }

    private static void AnalyzeReturn(
        OperationAnalysisContext context,
        INamedTypeSymbol? disposable,
        INamedTypeSymbol? asyncDisposable,
        INamedTypeSymbol? file)
    {
        var returned = (IReturnOperation)context.Operation;
        if (returned.ReturnedValue is not { } value
            || !IsCreation(SkipImplicitConversions(value), disposable, asyncDisposable, file)
            || ReturnTypeOf(returned, context.ContainingSymbol) is not { } returnType
            || (returnType.SpecialType is not SpecialType.System_Object && returnType.TypeKind is not TypeKind.Dynamic))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, value.Syntax.GetLocation()));
    }

    private static IOperation SkipImplicitConversions(IOperation value)
    {
        var current = value;
        while (current is IConversionOperation { IsImplicit: true, OperatorMethod: null } conversion)
        {
            current = conversion.Operand;
        }

        return current;
    }

    private static ITypeSymbol? ReturnTypeOf(IReturnOperation returned, ISymbol containing)
    {
        for (var current = returned.Parent; current is not null; current = current.Parent)
        {
            if (current is IAnonymousFunctionOperation lambda)
            {
                return lambda.Symbol.ReturnType;
            }

            if (current is ILocalFunctionOperation)
            {
                return null;
            }
        }

        return containing is IMethodSymbol { MethodKind: MethodKind.Ordinary or MethodKind.PropertyGet, IsAsync: false } method
            && !HasFixedSignature(method)
                ? method.ReturnType
                : null;
    }

    private static bool HasFixedSignature(IMethodSymbol method)
    {
        if (method.IsOverride || !method.ExplicitInterfaceImplementations.IsEmpty)
        {
            return true;
        }

        if (method.ContainingType is not { } type)
        {
            return false;
        }

        var implemented = method.AssociatedSymbol ?? method;
        foreach (var contract in type.AllInterfaces)
        {
            foreach (var member in contract.GetMembers())
            {
                if (SymbolEqualityComparer.Default.Equals(type.FindImplementationForInterfaceMember(member), implemented))
                {
                    return true;
                }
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
