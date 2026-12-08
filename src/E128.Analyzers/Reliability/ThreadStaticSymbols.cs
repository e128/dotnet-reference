using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Symbol queries for <c lang="csharp">System.ThreadStaticAttribute</c>. An auto-property or a
///     field-like event carries the attribute on its backing field through the
///     <c lang="csharp">field:</c> target, so the queries map each member to that field. The
///     backing field of a field-like event is hidden from the symbol model, so the query reads the
///     <c lang="csharp">field:</c> attribute lists from the event declaration instead. E128323
///     and E128324 share them.
/// </summary>
internal sealed class ThreadStaticSymbols
{
    internal const string AttributeMetadataName = "System.ThreadStaticAttribute";

    private readonly INamedTypeSymbol _attribute;
    private readonly Compilation _compilation;

    private ThreadStaticSymbols(INamedTypeSymbol attribute, Compilation compilation)
    {
        _attribute = attribute;
        _compilation = compilation;
    }

    internal static ThreadStaticSymbols? TryCreate(Compilation compilation)
    {
        return compilation.GetTypeByMetadataName(AttributeMetadataName) is { } attribute
            ? new ThreadStaticSymbols(attribute, compilation)
            : null;
    }

    internal bool HasAttribute(ISymbol symbol)
    {
        return symbol.GetAttributes().Any(data => SymbolEqualityComparer.Default.Equals(data.AttributeClass, _attribute));
    }

    /// <summary>
    ///     True when the storage of the member carries the attribute, whatever the member kind.
    /// </summary>
    internal bool HasStorageAttribute(ISymbol symbol)
    {
        var owner = symbol is IFieldSymbol { AssociatedSymbol: IEventSymbol associatedEvent } ? associatedEvent : symbol;
        if (owner is IEventSymbol eventSymbol)
        {
            return HasFieldTargetedAttribute(eventSymbol);
        }

        return FindStorage(symbol) is { } storage && HasAttribute(storage);
    }

    /// <summary>
    ///     True when the member is static and its storage carries the attribute.
    /// </summary>
    internal bool IsThreadStatic(ISymbol symbol)
    {
        return symbol.IsStatic && HasStorageAttribute(symbol);
    }

    /// <summary>
    ///     Returns the field that stores the value: the field itself, or the backing field of an
    ///     auto-property. Returns null when the member has no visible backing field.
    /// </summary>
    internal static IFieldSymbol? FindStorage(ISymbol symbol)
    {
        if (symbol is IFieldSymbol field)
        {
            return field;
        }

        if (symbol is not IPropertySymbol || symbol.OriginalDefinition.ContainingType is not { } container)
        {
            return null;
        }

        foreach (var member in container.GetMembers())
        {
            if (member is IFieldSymbol { AssociatedSymbol: { } associated } backing
                && SymbolEqualityComparer.Default.Equals(associated, symbol.OriginalDefinition))
            {
                return backing;
            }
        }

        return null;
    }

    private bool HasFieldTargetedAttribute(IEventSymbol eventSymbol)
    {
        foreach (var reference in eventSymbol.OriginalDefinition.DeclaringSyntaxReferences)
        {
            var declaration = reference.GetSyntax(CancellationToken.None).FirstAncestorOrSelf<EventFieldDeclarationSyntax>();
            if (declaration is not null && HasFieldTargetedAttribute(declaration))
            {
                return true;
            }
        }

        return false;
    }

    private bool HasFieldTargetedAttribute(EventFieldDeclarationSyntax declaration)
    {
        var model = _compilation.GetSemanticModel(declaration.SyntaxTree);
        foreach (var list in declaration.AttributeLists)
        {
            if (list.Target?.Identifier.IsKind(SyntaxKind.FieldKeyword) is not true)
            {
                continue;
            }

            foreach (var syntax in list.Attributes)
            {
                if (SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(syntax, CancellationToken.None).Symbol?.ContainingType, _attribute))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
