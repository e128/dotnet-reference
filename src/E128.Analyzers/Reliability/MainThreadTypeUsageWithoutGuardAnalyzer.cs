using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Text;
using System.Threading;
using E128.Analyzers.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128305: Flags a call, member access, event hookup, or cast that uses a main-thread type
///     before the member confirms or switches to the main thread. Equivalent to
///     Microsoft.VisualStudio.Threading.Analyzers VSTHRD010, narrowed to one member and without the
///     transitive caller analysis.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MainThreadTypeUsageWithoutGuardAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128305";

    internal const string AffineTypesKey = "e128_main_thread_affine_types";

    internal const string AssertingMethodsKey = "e128_main_thread_asserting_methods";

    internal const string SwitchingMethodsKey = "e128_main_thread_switching_methods";

    private const string ShellInteropNamespace = "Microsoft.VisualStudio.Shell.Interop";

    private const string ShellInteropInterfacePrefix = "IVs";

    private const string WildcardSuffix = ".*";

    private const string DefaultAssertingMethod = "Microsoft.VisualStudio.Shell.ThreadHelper.ThrowIfNotOnUIThread";

    private const string DefaultSwitchingMethod =
        "Microsoft.VisualStudio.Threading.JoinableTaskFactory.SwitchToMainThreadAsync";

    private static readonly char[] ListSeparators = [';', ','];

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Main-thread type is used before a thread check",
        "{0} requires the main thread. Call ThreadHelper.ThrowIfNotOnUIThread() or await SwitchToMainThreadAsync() before this use.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A main-thread type can fail or corrupt state when a background thread calls it. The rule reports a call, property or event use, or cast to such a type when no earlier statement in the same member or lambda confirms the main thread. Default main-thread types are the IVs* interfaces in Microsoft.VisualStudio.Shell.Interop. Add types with e128_main_thread_affine_types (separate entries with commas, because a semicolon starts a comment in an analyzer config file), add synchronous checks with e128_main_thread_asserting_methods, and add awaited switches with e128_main_thread_switching_methods. Equivalent to VSTHRD010 without transitive caller analysis.");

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
        if (XunitTestHelper.IsTestCompilation(context.Compilation, context.CancellationToken))
        {
            return;
        }

        var policy = Policy.Create(context.Options.AnalyzerConfigOptionsProvider.GlobalOptions);
        if (!policy.HasConfiguredTypes && !HasShellInteropNamespace(context.Compilation))
        {
            return;
        }

        context.RegisterOperationAction(
            operationContext => AnalyzeInvocation(operationContext, policy),
            OperationKind.Invocation);
        context.RegisterOperationAction(
            operationContext => AnalyzeProperty(operationContext, policy),
            OperationKind.PropertyReference);
        context.RegisterOperationAction(
            operationContext => AnalyzeEvent(operationContext, policy),
            OperationKind.EventReference);
        context.RegisterSyntaxNodeAction(
            nodeContext => AnalyzeCast(nodeContext, policy),
            SyntaxKind.CastExpression,
            SyntaxKind.AsExpression,
            SyntaxKind.IsExpression,
            SyntaxKind.DeclarationPattern);
    }

    private static bool HasShellInteropNamespace(Compilation compilation)
    {
        var current = compilation.GlobalNamespace;
        foreach (var part in ShellInteropNamespace.Split('.'))
        {
            INamespaceSymbol? next = null;
            foreach (var member in current.GetNamespaceMembers())
            {
                if (string.Equals(member.Name, part, StringComparison.Ordinal))
                {
                    next = member;
                    break;
                }
            }

            if (next is null)
            {
                return false;
            }

            current = next;
        }

        return true;
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context, Policy policy)
    {
        var invocation = (IInvocationOperation)context.Operation;
        AnalyzeMemberUse(context, policy, invocation.TargetMethod);
    }

    private static void AnalyzeProperty(OperationAnalysisContext context, Policy policy)
    {
        var reference = (IPropertyReferenceOperation)context.Operation;
        AnalyzeMemberUse(context, policy, reference.Property);
    }

    private static void AnalyzeEvent(OperationAnalysisContext context, Policy policy)
    {
        var reference = (IEventReferenceOperation)context.Operation;
        AnalyzeMemberUse(context, policy, reference.Event);
    }

    private static void AnalyzeMemberUse(OperationAnalysisContext context, Policy policy, ISymbol member)
    {
        var operation = context.Operation;
        if (operation.IsImplicit
            || operation.SemanticModel is not { } model
            || IsInsideNameOf(operation)
            || policy.FindAffineOwner(member) is not { } owner
            || HasGuardBefore(operation.Syntax, model, policy, context.CancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, NameOf(operation.Syntax).GetLocation(), owner.Name));
    }

    private static void AnalyzeCast(SyntaxNodeAnalysisContext context, Policy policy)
    {
        var typeSyntax = context.Node switch
        {
            CastExpressionSyntax cast => cast.Type,
            BinaryExpressionSyntax binary => binary.Right as TypeSyntax,
            DeclarationPatternSyntax pattern => pattern.Type,
            _ => null
        };

        if (typeSyntax is null
            || context.SemanticModel.GetTypeInfo(typeSyntax, context.CancellationToken).Type
                is not INamedTypeSymbol type
            || !policy.IsAffineType(type)
            || HasGuardBefore(context.Node, context.SemanticModel, policy, context.CancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, typeSyntax.GetLocation(), type.Name));
    }

    private static bool IsInsideNameOf(IOperation operation)
    {
        for (var current = operation.Parent; current is not null; current = current.Parent)
        {
            if (current.Kind is OperationKind.NameOf)
            {
                return true;
            }
        }

        return false;
    }

    private static SyntaxNode NameOf(SyntaxNode usage)
    {
        var expression = usage is InvocationExpressionSyntax invocation ? invocation.Expression : usage;
        return expression switch
        {
            MemberAccessExpressionSyntax access => access.Name,
            MemberBindingExpressionSyntax binding => binding.Name,
            _ => expression
        };
    }

    private static bool HasGuardBefore(
        SyntaxNode usage,
        SemanticModel model,
        Policy policy,
        CancellationToken cancellationToken)
    {
        if (FindBoundary(usage) is not { } boundary)
        {
            return false;
        }

        foreach (var node in boundary.DescendantNodes(candidate => candidate == boundary || IsNotNestedFunction(candidate)))
        {
            if (node is InvocationExpressionSyntax invocation
                && invocation.Span.End <= usage.SpanStart
                && IsGuard(invocation, model, policy, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsGuard(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        Policy policy,
        CancellationToken cancellationToken)
    {
        if (model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method)
        {
            return false;
        }

        var name = QualifiedName(method.OriginalDefinition);
        return policy.IsAssertingMethod(name)
               || (policy.IsSwitchingMethod(name) && IsAwaited(invocation));
    }

    private static bool IsAwaited(InvocationExpressionSyntax invocation)
    {
        var current = invocation.Parent;
        while (current is ParenthesizedExpressionSyntax)
        {
            current = current.Parent;
        }

        return current is AwaitExpressionSyntax;
    }

    private static SyntaxNode? FindBoundary(SyntaxNode usage)
    {
        for (var current = usage.Parent; current is not null; current = current.Parent)
        {
            if (current is BaseTypeDeclarationSyntax)
            {
                return null;
            }

            if (current is AnonymousFunctionExpressionSyntax
                or LocalFunctionStatementSyntax
                or BaseMethodDeclarationSyntax
                or AccessorDeclarationSyntax)
            {
                return current;
            }
        }

        return null;
    }

    private static bool IsNotNestedFunction(SyntaxNode node)
    {
        return node is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax);
    }

    private static string QualifiedName(ISymbol symbol)
    {
        var builder = new StringBuilder(symbol.Name);
        for (var container = symbol.ContainingSymbol;
             container is INamedTypeSymbol or INamespaceSymbol { IsGlobalNamespace: false };
             container = container.ContainingSymbol)
        {
            builder.Insert(0, '.').Insert(0, container.Name);
        }

        return builder.ToString();
    }

    private sealed class Policy
    {
        private readonly HashSet<string> _types;

        private readonly HashSet<string> _wildcardNamespaces;

        private readonly HashSet<string> _excludedTypes;

        private readonly HashSet<string> _assertingMethods;

        private readonly HashSet<string> _switchingMethods;

        private Policy(
            HashSet<string> types,
            HashSet<string> wildcardNamespaces,
            HashSet<string> excludedTypes,
            HashSet<string> assertingMethods,
            HashSet<string> switchingMethods)
        {
            _types = types;
            _wildcardNamespaces = wildcardNamespaces;
            _excludedTypes = excludedTypes;
            _assertingMethods = assertingMethods;
            _switchingMethods = switchingMethods;
        }

        internal bool HasConfiguredTypes => _types.Count > 0 || _wildcardNamespaces.Count > 0;

        private static string NamespaceName(INamedTypeSymbol type)
        {
            return type.ContainingNamespace is { IsGlobalNamespace: false } containing
                ? QualifiedName(containing)
                : string.Empty;
        }

        internal static Policy Create(AnalyzerConfigOptions options)
        {
            var types = new HashSet<string>(StringComparer.Ordinal);
            var wildcardNamespaces = new HashSet<string>(StringComparer.Ordinal);
            var excludedTypes = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in ReadList(options, AffineTypesKey))
            {
                AddTypeEntry(entry, types, wildcardNamespaces, excludedTypes);
            }

            var asserting = new HashSet<string>(StringComparer.Ordinal) { DefaultAssertingMethod };
            asserting.UnionWith(ReadList(options, AssertingMethodsKey));
            var switching = new HashSet<string>(StringComparer.Ordinal) { DefaultSwitchingMethod };
            switching.UnionWith(ReadList(options, SwitchingMethodsKey));

            return new Policy(types, wildcardNamespaces, excludedTypes, asserting, switching);
        }

        internal bool IsAssertingMethod(string qualifiedName)
        {
            return _assertingMethods.Contains(qualifiedName);
        }

        internal bool IsSwitchingMethod(string qualifiedName)
        {
            return _switchingMethods.Contains(qualifiedName);
        }

        internal bool IsAffineType(INamedTypeSymbol type)
        {
            var original = type.OriginalDefinition;
            if (HasConfiguredTypes || _excludedTypes.Count > 0)
            {
                var name = QualifiedName(original);
                if (_excludedTypes.Contains(name))
                {
                    return false;
                }

                if (_types.Contains(name)
                    || (original.ContainingType is null && _wildcardNamespaces.Contains(NamespaceName(original))))
                {
                    return true;
                }
            }

            return original.TypeKind is TypeKind.Interface
                   && original.ContainingType is null
                   && original.Name.StartsWith(ShellInteropInterfacePrefix, StringComparison.Ordinal)
                   && string.Equals(NamespaceName(original), ShellInteropNamespace, StringComparison.Ordinal);
        }

        internal INamedTypeSymbol? FindAffineOwner(ISymbol member)
        {
            var owner = member.ContainingType;
            if (owner is null)
            {
                return null;
            }

            if (IsAffineType(owner))
            {
                return owner;
            }

            if (owner.TypeKind is TypeKind.Interface || member.IsStatic)
            {
                return null;
            }

            foreach (var contract in owner.AllInterfaces)
            {
                if (IsAffineType(contract) && ImplementsInterfaceMember(owner, contract, member))
                {
                    return contract;
                }
            }

            return null;
        }

        private static bool ImplementsInterfaceMember(INamedTypeSymbol owner, INamedTypeSymbol contract, ISymbol member)
        {
            foreach (var contractMember in contract.GetMembers())
            {
                if (contractMember.Kind == member.Kind
                    && SymbolEqualityComparer.Default.Equals(
                        owner.FindImplementationForInterfaceMember(contractMember),
                        member))
                {
                    return true;
                }
            }

            return false;
        }

        private static void AddTypeEntry(
            string entry,
            HashSet<string> types,
            HashSet<string> wildcardNamespaces,
            HashSet<string> excludedTypes)
        {
            if (entry.StartsWith("!", StringComparison.Ordinal))
            {
                excludedTypes.Add(entry.Substring(1).Trim());
            }
            else if (entry.EndsWith(WildcardSuffix, StringComparison.Ordinal))
            {
                wildcardNamespaces.Add(entry.Substring(0, entry.Length - WildcardSuffix.Length));
            }
            else
            {
                types.Add(entry);
            }
        }

        private static IEnumerable<string> ReadList(AnalyzerConfigOptions options, string key)
        {
            if (!options.TryGetValue(key, out var text))
            {
                yield break;
            }

            foreach (var part in text.Split(ListSeparators, StringSplitOptions.RemoveEmptyEntries))
            {
                var trimmed = part.Trim();
                if (trimmed.Length > 0)
                {
                    yield return trimmed;
                }
            }
        }
    }
}
