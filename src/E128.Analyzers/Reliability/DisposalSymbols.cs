using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

internal sealed class DisposalSymbols
{
    internal const string FileMetadataName = "System.IO.File";

    private static readonly ImmutableHashSet<string> FileFactoryNames = ImmutableHashSet.Create(
        StringComparer.Ordinal, "Open", "OpenRead", "OpenWrite", "OpenText", "Create", "CreateText", "AppendText");

    private readonly INamedTypeSymbol _disposable;
    private readonly INamedTypeSymbol? _asyncDisposable;
    private readonly IMethodSymbol? _suppressFinalize;
    private readonly INamedTypeSymbol? _valueTask;
    private readonly INamedTypeSymbol? _valueTaskOfT;

    private DisposalSymbols(Compilation compilation, INamedTypeSymbol disposable)
    {
        _disposable = disposable;
        _asyncDisposable = FrameworkTypes.ResolveUnique(compilation, "System.IAsyncDisposable");
        _suppressFinalize = SingleMethod(
            FrameworkTypes.ResolveUnique(compilation, "System.GC"),
            "SuppressFinalize",
            1);
        _valueTask = FrameworkTypes.ResolveUnique(compilation, "System.Threading.Tasks.ValueTask");
        _valueTaskOfT = FrameworkTypes.ResolveUnique(compilation, "System.Threading.Tasks.ValueTask`1");
        DisposeMethod = SingleMethod(disposable, "Dispose", 0);
        DisposeAsyncMethod = SingleMethod(_asyncDisposable, "DisposeAsync", 0);
    }

    internal IMethodSymbol? DisposeMethod { get; }

    internal IMethodSymbol? DisposeAsyncMethod { get; }

    internal static DisposalSymbols? Create(Compilation compilation)
    {
        var disposable = FrameworkTypes.ResolveUnique(compilation, "System.IDisposable");
        return disposable is null ? null : new DisposalSymbols(compilation, disposable);
    }

    internal bool IsDisposable(ITypeSymbol? type)
    {
        return ImplementsContract(type, _disposable);
    }

    internal bool DeclaresAsyncDisposable(INamedTypeSymbol type)
    {
        return ImplementsContract(type, _asyncDisposable);
    }

    internal bool IsSuppressFinalize(IMethodSymbol method)
    {
        return SymbolEqualityComparer.Default.Equals(method, _suppressFinalize);
    }

    internal bool IsValueTask(ITypeSymbol? type)
    {
        return SymbolEqualityComparer.Default.Equals(type, _valueTask)
            || TypeSymbols.MatchesOriginalDefinition(type, _valueTaskOfT);
    }

    internal bool ImplementsDispose(IMethodSymbol method, INamedTypeSymbol type)
    {
        return ImplementsMember(method, type, DisposeMethod);
    }

    internal static bool IsThis(IOperation? operation)
    {
        return operation is not null
            && OperationUnwrapper.IdentityOrReferenceConversions(operation) is IInstanceReferenceOperation
            {
                ReferenceKind: InstanceReferenceKind.ContainingTypeInstance,
            };
    }

    /// <summary>
    ///     Returns true when <paramref name="method" /> is a <c lang="csharp">System.IO.File</c> factory
    ///     that opens or creates a stream or writer. A null <paramref name="file" /> matches nothing.
    /// </summary>
    internal static bool IsFileFactory(IMethodSymbol method, INamedTypeSymbol? file)
    {
        return file is not null
            && SymbolEqualityComparer.Default.Equals(method.ContainingType, file)
            && FileFactoryNames.Contains(method.Name);
    }

    internal static bool CallsOwnDisposeBool(IInvocationOperation call, INamedTypeSymbol type)
    {
        return IsDisposeBool(call.TargetMethod)
            && SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType, type)
            && IsThis(call.Instance)
            && call.Arguments.Length is 1;
    }

    internal static bool IsDisposeBool(IMethodSymbol method)
    {
        return method is
        {
            MethodKind: MethodKind.Ordinary,
            IsStatic: false,
            ReturnsVoid: true,
            Parameters.Length: 1,
        }
            && string.Equals(method.Name, "Dispose", StringComparison.Ordinal)
            && method.Parameters[0].Type.SpecialType is SpecialType.System_Boolean;
    }

    internal static bool HasFinalizerInChain(INamedTypeSymbol type)
    {
        for (var current = type;
             current is not null && current.SpecialType is not SpecialType.System_Object;
             current = current.BaseType)
        {
            foreach (var member in current.GetMembers("Finalize"))
            {
                if (member is IMethodSymbol { Parameters.Length: 0 } finalize
                    && (finalize.MethodKind is MethodKind.Destructor || finalize.IsOverride))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool ImplementsMember(IMethodSymbol method, INamedTypeSymbol type, IMethodSymbol? contract)
    {
        if (contract is null)
        {
            return false;
        }

        if (SymbolEqualityComparer.Default.Equals(method, contract))
        {
            return true;
        }

        foreach (var explicitImplementation in method.ExplicitInterfaceImplementations)
        {
            if (SymbolEqualityComparer.Default.Equals(explicitImplementation, contract))
            {
                return true;
            }
        }

        var implementation = type.FindImplementationForInterfaceMember(contract);
        for (var current = method; current is not null; current = current.OverriddenMethod)
        {
            if (SymbolEqualityComparer.Default.Equals(current, implementation))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ImplementsContract(ITypeSymbol? type, INamedTypeSymbol? contract)
    {
        if (type is null || contract is null)
        {
            return false;
        }

        if (SymbolEqualityComparer.Default.Equals(type, contract))
        {
            return true;
        }

        foreach (var implemented in type.AllInterfaces)
        {
            if (SymbolEqualityComparer.Default.Equals(implemented, contract))
            {
                return true;
            }
        }

        return type is ITypeParameterSymbol typeParameter && ImplementsConstraint(typeParameter, contract);
    }

    private static bool ImplementsConstraint(ITypeParameterSymbol typeParameter, INamedTypeSymbol contract)
    {
        foreach (var constraint in typeParameter.ConstraintTypes)
        {
            if (ImplementsContract(constraint, contract))
            {
                return true;
            }
        }

        return false;
    }

    private static IMethodSymbol? SingleMethod(INamedTypeSymbol? type, string name, int parameterCount)
    {
        if (type is null)
        {
            return null;
        }

        IMethodSymbol? found = null;
        foreach (var member in type.GetMembers(name))
        {
            if (member is IMethodSymbol method && method.Parameters.Length == parameterCount)
            {
                if (found is not null)
                {
                    return null;
                }

                found = method;
            }
        }

        return found;
    }
}
