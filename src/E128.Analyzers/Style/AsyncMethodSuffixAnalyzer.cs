using System;
using System.Collections.Immutable;
using System.Linq;
using E128.Analyzers.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Style;

/// <summary>
///     E128300: Flags a method whose Async suffix disagrees with its return type. A method that
///     returns Task, ValueTask, IAsyncEnumerable, or IAsyncEnumerator ends in Async. A method
///     that returns something else, and that nothing can await, does not. Ported from
///     Microsoft.VisualStudio.Threading.Analyzers VSTHRD200.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AsyncMethodSuffixAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128300";
    internal const string SuggestedNameKey = "SuggestedName";
    internal const string RenameSafeKey = "RenameSafe";
    internal const string RenameSafeValue = "true";

    private const string AsyncSuffix = "Async";
    private const string AsyncEnumerableMetadataName = "System.Collections.Generic.IAsyncEnumerable`1";
    private const string AsyncEnumeratorMetadataName = "System.Collections.Generic.IAsyncEnumerator`1";
    private const string NotifyCompletionMetadataName = "System.Runtime.CompilerServices.INotifyCompletion";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Async suffix does not match the return type",
        "Rename method '{0}' to '{1}'. A method that returns an awaitable ends in Async, and any other method does not.",
        "E128-Style",
        DiagnosticSeverity.Warning,
        true,
        "A method that returns Task, ValueTask, IAsyncEnumerable, or IAsyncEnumerator ends in Async, so a caller sees " +
        "at the call site that the method is asynchronous. A method with the suffix that returns a type nothing can " +
        "await misleads the caller. The rule skips overrides, interface implementations, operators, Main, DisposeAsyncCore, and test " +
        "compilations, because those names are not yours to choose. The code fix renames a private method only.");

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

    private static bool HasUnrenameableShape(IMethodSymbol method)
    {
        return method.MethodKind is not MethodKind.Ordinary
               || method.DeclaredAccessibility is not Accessibility.Private
               || method.IsPartialDefinition
               || method.PartialImplementationPart is not null
               || method.PartialDefinitionPart is not null
               || method.IsExtern;
    }

    private static bool IsRenameSafe(IMethodSymbol method, string newName)
    {
        if (HasUnrenameableShape(method)
            || string.Equals(method.ContainingType.Name, newName, StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var member in method.ContainingType.GetMembers(newName))
        {
            if (member is not IMethodSymbol other || HasSameParameters(method, other))
            {
                return false;
            }
        }

        return true;
    }

    private static void OnCompilationStart(CompilationStartAnalysisContext context)
    {
        if (XunitTestHelper.IsTestCompilation(context.Compilation, context.CancellationToken))
        {
            return;
        }

        var types = new AwaitableTypes(
            MetadataTypes.Find(context.Compilation, AsyncEnumerableMetadataName),
            MetadataTypes.Find(context.Compilation, AsyncEnumeratorMetadataName),
            MetadataTypes.Find(context.Compilation, NotifyCompletionMetadataName));

        context.RegisterSyntaxNodeAction(
            nodeContext => AnalyzeMethod(nodeContext, types),
            SyntaxKind.MethodDeclaration);
        context.RegisterSyntaxNodeAction(
            nodeContext => AnalyzeLocalFunction(nodeContext, types),
            SyntaxKind.LocalFunctionStatement);
    }

    private static void AnalyzeMethod(SyntaxNodeAnalysisContext context, AwaitableTypes types)
    {
        var declaration = (MethodDeclarationSyntax)context.Node;
        if (context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken) is not { } method
            || method.MethodKind is not MethodKind.Ordinary
            || PartialMembers.IsImplementationPart(method)
            || method.IsOverride
            || IsMain(method)
            || IsDisposeAsyncCore(method)
            || InterfaceMembers.Implements(method))
        {
            return;
        }

        Check(context, method, declaration.Identifier, types, renameCandidate: true);
    }

    private static void AnalyzeLocalFunction(SyntaxNodeAnalysisContext context, AwaitableTypes types)
    {
        var declaration = (LocalFunctionStatementSyntax)context.Node;
        if (context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken) is not { } method)
        {
            return;
        }

        Check(context, method, declaration.Identifier, types, renameCandidate: false);
    }

    private static bool IsMain(IMethodSymbol method)
    {
        return method.IsStatic && string.Equals(method.Name, "Main", StringComparison.Ordinal);
    }

    private static bool IsDisposeAsyncCore(IMethodSymbol method)
    {
        return method.Parameters.IsEmpty && string.Equals(method.Name, "DisposeAsyncCore", StringComparison.Ordinal);
    }

    private static void Check(
        SyntaxNodeAnalysisContext context,
        IMethodSymbol method,
        SyntaxToken identifier,
        AwaitableTypes types,
        bool renameCandidate)
    {
        var name = method.Name;
        if (string.Equals(name, AsyncSuffix, StringComparison.Ordinal))
        {
            return;
        }

        var hasSuffix = name.EndsWith(AsyncSuffix, StringComparison.Ordinal);
        var expectsSuffix = ExpectsSuffix(context, method, identifier, types, hasSuffix);
        if (expectsSuffix is not { } expected || expected == hasSuffix)
        {
            return;
        }

        var newName = expected
            ? name + AsyncSuffix
            : name.Substring(0, name.Length - AsyncSuffix.Length);

        var properties = ImmutableDictionary<string, string?>.Empty.Add(SuggestedNameKey, newName);
        if (renameCandidate && IsRenameSafe(method, newName))
        {
            properties = properties.Add(RenameSafeKey, RenameSafeValue);
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, identifier.GetLocation(), properties, name, newName));
    }

    private static bool? ExpectsSuffix(
        SyntaxNodeAnalysisContext context,
        IMethodSymbol method,
        SyntaxToken identifier,
        AwaitableTypes types,
        bool hasSuffix)
    {
        if (method.ReturnsVoid)
        {
            return method.IsAsync ? null : false;
        }

        var returnType = method.ReturnType;
        if (returnType.TypeKind is TypeKind.Error or TypeKind.TypeParameter or TypeKind.Dynamic)
        {
            return null;
        }

        if (RequiresSuffix(returnType, types))
        {
            return true;
        }

        if (!hasSuffix)
        {
            return null;
        }

        return IsAwaitable(context, returnType, identifier, types) ? null : false;
    }

    private static bool RequiresSuffix(ITypeSymbol returnType, AwaitableTypes types)
    {
        if (TypeSymbols.FindBaseType(
                returnType,
                static type => type is INamedTypeSymbol named && TaskTypes.IsTaskOrValueTask(named)) is not null)
        {
            return true;
        }

        if (IsAsyncSequence(returnType, types))
        {
            return true;
        }

        return returnType.AllInterfaces.Any(iface => IsAsyncSequence(iface, types));
    }

    private static bool IsAsyncSequence(ITypeSymbol type, AwaitableTypes types)
    {
        return MetadataTypes.ContainsOriginalDefinition(types.AsyncEnumerable, type)
               || MetadataTypes.ContainsOriginalDefinition(types.AsyncEnumerator, type);
    }

    private static bool IsAwaitable(
        SyntaxNodeAnalysisContext context,
        ITypeSymbol type,
        SyntaxToken identifier,
        AwaitableTypes types)
    {
        if (type.TypeKind is TypeKind.Pointer or TypeKind.FunctionPointer)
        {
            return false;
        }

        foreach (var symbol in context.SemanticModel.LookupSymbols(
                     identifier.SpanStart,
                     type,
                     "GetAwaiter",
                     includeReducedExtensionMethods: true))
        {
            if (symbol is IMethodSymbol { ReturnsVoid: false } method
                && method.Parameters.IsEmpty
                && IsValidAwaiter(method.ReturnType, types))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsValidAwaiter(ITypeSymbol awaiter, AwaitableTypes types)
    {
        return HasMember(
                   awaiter,
                   "IsCompleted",
                   static member => member is IPropertySymbol { GetMethod: not null } property
                                    && property.Type.SpecialType is SpecialType.System_Boolean)
               && HasMember(
                   awaiter,
                   "GetResult",
                   static member => member is IMethodSymbol method && method.Parameters.IsEmpty)
               && awaiter.AllInterfaces.Any(iface => MetadataTypes.Contains(types.NotifyCompletion, iface));
    }

    private static bool HasMember(ITypeSymbol type, string name, Func<ISymbol, bool> predicate)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.GetMembers(name).Any(predicate))
            {
                return true;
            }
        }

        return type.AllInterfaces.Any(iface => iface.GetMembers(name).Any(predicate));
    }

    private static bool HasSameParameters(IMethodSymbol first, IMethodSymbol second)
    {
        if (first.Parameters.Length != second.Parameters.Length)
        {
            return false;
        }

        for (var index = 0; index < first.Parameters.Length; index++)
        {
            var left = first.Parameters[index];
            var right = second.Parameters[index];
            if (left.RefKind != right.RefKind
                || !SymbolEqualityComparer.Default.Equals(left.Type, right.Type))
            {
                return false;
            }
        }

        return true;
    }

    private sealed class AwaitableTypes
    {
        internal AwaitableTypes(
            ImmutableArray<INamedTypeSymbol> asyncEnumerable,
            ImmutableArray<INamedTypeSymbol> asyncEnumerator,
            ImmutableArray<INamedTypeSymbol> notifyCompletion)
        {
            AsyncEnumerable = asyncEnumerable;
            AsyncEnumerator = asyncEnumerator;
            NotifyCompletion = notifyCompletion;
        }

        internal ImmutableArray<INamedTypeSymbol> AsyncEnumerable { get; }

        internal ImmutableArray<INamedTypeSymbol> AsyncEnumerator { get; }

        internal ImmutableArray<INamedTypeSymbol> NotifyCompletion { get; }
    }
}
