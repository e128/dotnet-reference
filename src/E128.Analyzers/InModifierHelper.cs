using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers;

internal static class InModifierHelper
{
    private static readonly SyntaxKind[] ModifierOrder =
    [
        SyntaxKind.PublicKeyword,
        SyntaxKind.PrivateKeyword,
        SyntaxKind.ProtectedKeyword,
        SyntaxKind.InternalKeyword,
        SyntaxKind.FileKeyword,
        SyntaxKind.StaticKeyword,
        SyntaxKind.ExternKeyword,
        SyntaxKind.NewKeyword,
        SyntaxKind.VirtualKeyword,
        SyntaxKind.AbstractKeyword,
        SyntaxKind.SealedKeyword,
        SyntaxKind.OverrideKeyword,
        SyntaxKind.ReadOnlyKeyword,
        SyntaxKind.UnsafeKeyword,
        SyntaxKind.RequiredKeyword,
        SyntaxKind.VolatileKeyword,
        SyntaxKind.AsyncKeyword,
        SyntaxKind.PartialKeyword
    ];

    /// <summary>
    ///     Adds a modifier token at the position the language reference defines. Returns the input
    ///     unchanged when the modifier is already present.
    /// </summary>
    internal static SyntaxTokenList AddModifier(SyntaxTokenList modifiers, SyntaxKind kind)
    {
        if (modifiers.Any(modifier => modifier.IsKind(kind)))
        {
            return modifiers;
        }

        var rank = RankOf(kind);
        var insertIndex = modifiers.Count;

        for (var i = 0; i < modifiers.Count; i++)
        {
            if (RankOf(modifiers[i].Kind()) > rank)
            {
                insertIndex = i;
                break;
            }
        }

        var token = SyntaxFactory.Token(kind).WithTrailingTrivia(SyntaxFactory.Space);
        if (insertIndex > 0 || modifiers.Count is 0)
        {
            return modifiers.Insert(insertIndex, token);
        }

        var first = modifiers[0];
        return modifiers
            .Replace(first, first.WithLeadingTrivia(SyntaxTriviaList.Empty))
            .Insert(0, token.WithLeadingTrivia(first.LeadingTrivia));
    }

    private static int RankOf(SyntaxKind kind)
    {
        var rank = Array.IndexOf(ModifierOrder, kind);
        return rank < 0 ? ModifierOrder.Length : rank;
    }

    internal static bool HasInModifier(ParameterSyntax parameter)
    {
        foreach (var modifier in parameter.Modifiers)
        {
            if (modifier.IsKind(SyntaxKind.InKeyword))
            {
                return true;
            }
        }

        return false;
    }

    internal static ParameterSyntax RemoveInModifier(ParameterSyntax parameter)
    {
        var newModifiers = new SyntaxTokenList();
        foreach (var modifier in parameter.Modifiers)
        {
            if (!modifier.IsKind(SyntaxKind.InKeyword))
            {
                newModifiers = newModifiers.Add(modifier);
            }
        }

        var result = parameter.WithModifiers(newModifiers);

        if (!newModifiers.Any() && parameter.Type is not null)
        {
            var leadingTrivia = parameter.Modifiers[0].LeadingTrivia;
            result = result.WithType(parameter.Type.WithLeadingTrivia(leadingTrivia));
        }

        return result;
    }
}
