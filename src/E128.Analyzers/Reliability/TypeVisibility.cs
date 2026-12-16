using Microsoft.CodeAnalysis;

namespace E128.Analyzers.Reliability;

internal static class TypeVisibility
{
    internal static bool IsExternallyVisible(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.ContainingType)
        {
            var visible = current.DeclaredAccessibility is Accessibility.Public
                || (current.DeclaredAccessibility is Accessibility.Protected or Accessibility.ProtectedOrInternal
                    && current.ContainingType is { IsSealed: false });
            if (!visible)
            {
                return false;
            }
        }

        return true;
    }
}
