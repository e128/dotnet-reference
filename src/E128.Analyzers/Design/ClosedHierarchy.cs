using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Design;

/// <summary>
///     Shared analysis for the rules that suggest the <c lang="csharp">closed</c> modifier on an
///     internal abstract base with a derivation in the current compilation. A compilation that grants a
///     friend assembly internals access is skipped, because the friend can derive from the base too.
///     E128219 owns the memberless base, and E128225 owns the base that declares members.
/// </summary>
internal static class ClosedHierarchy
{
    private const string ClosedAttributeName = "IsClosedTypeAttribute";

    private const string CompilerServicesNamespace = "System.Runtime.CompilerServices";

    private const string InternalsVisibleToAttributeName = "InternalsVisibleToAttribute";

    internal static void Register(AnalysisContext context, DiagnosticDescriptor rule, bool memberless)
    {
        context.RegisterCompilationStartAction(startContext =>
        {
            if (startContext.Compilation.Assembly.GetAttributes().Any(static attribute =>
                    TypeSymbols.IsNamed(attribute.AttributeClass, InternalsVisibleToAttributeName, CompilerServicesNamespace)))
            {
                return;
            }

            var candidates = new ConcurrentBag<(INamedTypeSymbol Type, Location Location)>();
            var derivations = new ConcurrentBag<INamedTypeSymbol>();

            startContext.RegisterSymbolAction(
                symbolContext => CollectCandidates(symbolContext, candidates, memberless),
                SymbolKind.NamedType);

            startContext.RegisterSymbolAction(
                symbolContext => CollectDerivations(symbolContext, derivations),
                SymbolKind.NamedType);

            startContext.RegisterCompilationEndAction(
                compilationContext => ReportCandidates(compilationContext, rule, candidates, derivations));
        });
    }

    /// <summary>
    ///     True when the type already carries the <c lang="csharp">closed</c> modifier, in source
    ///     or through the compiler attribute.
    /// </summary>
    internal static bool IsClosed(INamedTypeSymbol type)
    {
        if (type.DeclaringSyntaxReferences.Any(static reference =>
                reference.GetSyntax(CancellationToken.None)
                    is TypeDeclarationSyntax { Modifiers: var modifiers }
                && modifiers.IndexOf(SyntaxKind.ClosedKeyword) >= 0))
        {
            return true;
        }

        return type.GetAttributes().Any(static attribute =>
            TypeSymbols.IsNamed(attribute.AttributeClass, ClosedAttributeName, CompilerServicesNamespace));
    }

    /// <summary>
    ///     Returns the case types of a closed hierarchy: each direct descendant that is not closed,
    ///     with a closed descendant expanded to its own descendants. A generic closed type or
    ///     descendant yields an empty list.
    /// </summary>
    internal static ImmutableArray<ITypeSymbol> CaseTypes(INamedTypeSymbol closed, Compilation compilation)
    {
        if (closed.IsGenericType)
        {
            return [];
        }

        var derivedByBase = new Dictionary<INamedTypeSymbol, List<INamedTypeSymbol>>(SymbolEqualityComparer.Default);
        CollectDerivedTypes(compilation.Assembly.GlobalNamespace, derivedByBase);

        var cases = ImmutableArray.CreateBuilder<ITypeSymbol>();
        return TryExpandClosed(closed, derivedByBase, cases) ? cases.ToImmutable() : [];
    }

    private static bool TryExpandClosed(
        INamedTypeSymbol closed,
        Dictionary<INamedTypeSymbol, List<INamedTypeSymbol>> derivedByBase,
        ImmutableArray<ITypeSymbol>.Builder cases)
    {
        var pending = new Stack<(INamedTypeSymbol Closed, int Index)>();
        pending.Push((closed, 0));

        while (pending.Count > 0)
        {
            var (current, index) = pending.Pop();
            if (!derivedByBase.TryGetValue(current, out var children) || index >= children.Count)
            {
                continue;
            }

            pending.Push((current, index + 1));
            var child = children[index];
            if (child.IsGenericType)
            {
                return false;
            }

            if (!IsClosed(child))
            {
                cases.Add(child);
            }
            else
            {
                pending.Push((child, 0));
            }
        }

        return true;
    }

    private static void CollectDerivedTypes(
        INamespaceOrTypeSymbol root,
        Dictionary<INamedTypeSymbol, List<INamedTypeSymbol>> derivedByBase)
    {
        var pending = new Stack<INamespaceOrTypeSymbol>();
        pending.Push(root);

        while (pending.Count > 0)
        {
            var scope = pending.Pop();
            var children = new List<INamespaceOrTypeSymbol>();
            foreach (var member in scope.GetMembers())
            {
                if (member is INamespaceSymbol @namespace)
                {
                    children.Add(@namespace);
                }
                else if (member is INamedTypeSymbol type)
                {
                    AddDerived(type, derivedByBase);
                    children.Add(type);
                }
            }

            for (var index = children.Count - 1; index >= 0; index--)
            {
                pending.Push(children[index]);
            }
        }
    }

    private static void AddDerived(
        INamedTypeSymbol type,
        Dictionary<INamedTypeSymbol, List<INamedTypeSymbol>> derivedByBase)
    {
        if (type.BaseType is not { } baseType)
        {
            return;
        }

        var key = baseType.OriginalDefinition;
        if (!derivedByBase.TryGetValue(key, out var children))
        {
            children = [];
            derivedByBase[key] = children;
        }

        children.Add(type);
    }

    private static void CollectCandidates(
        SymbolAnalysisContext context,
        ConcurrentBag<(INamedTypeSymbol Type, Location Location)> candidates,
        bool memberless)
    {
        var type = (INamedTypeSymbol)context.Symbol;

        if (type.TypeKind is not TypeKind.Class
            || !type.IsAbstract
            || type.DeclaredAccessibility is not Accessibility.Internal
            || IsClosed(type)
            || !HasMatchingDeclaration(type, memberless))
        {
            return;
        }

        if (type.Locations.FirstOrDefault() is not { } location)
        {
            return;
        }

        candidates.Add((type, location));
    }

    private static bool HasMatchingDeclaration(INamedTypeSymbol type, bool memberless)
    {
        var references = type.DeclaringSyntaxReferences;
        if (references.Length is 0)
        {
            return false;
        }

        foreach (var reference in references)
        {
            if (reference.GetSyntax(CancellationToken.None) is not TypeDeclarationSyntax declaration
                || !MatchesMemberShape(declaration, memberless))
            {
                return false;
            }

            if (declaration is RecordDeclarationSyntax record && (!memberless || record.ParameterList is not null))
            {
                return false;
            }
        }

        return true;
    }

    private static bool MatchesMemberShape(TypeDeclarationSyntax declaration, bool memberless)
    {
        return memberless
            ? declaration.Members.Count is 0
            : declaration.Members.Count is not 0;
    }

    private static void CollectDerivations(
        SymbolAnalysisContext context,
        ConcurrentBag<INamedTypeSymbol> derivations)
    {
        var type = (INamedTypeSymbol)context.Symbol;

        var baseType = type.BaseType;
        if (baseType is null || baseType.SpecialType is SpecialType.System_Object || baseType.TypeKind is not TypeKind.Class)
        {
            return;
        }

        derivations.Add(baseType.OriginalDefinition);
    }

    private static void ReportCandidates(
        CompilationAnalysisContext context,
        DiagnosticDescriptor rule,
        ConcurrentBag<(INamedTypeSymbol Type, Location Location)> candidates,
        ConcurrentBag<INamedTypeSymbol> derivations)
    {
        var derivedTypes = new HashSet<INamedTypeSymbol>(derivations, SymbolEqualityComparer.Default);
        foreach (var (type, location) in candidates)
        {
            if (!derivedTypes.Contains(type))
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(rule, location, type.Name));
        }
    }
}
