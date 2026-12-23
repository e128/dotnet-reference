using Microsoft.CodeAnalysis;

namespace E128.Analyzers;

/// <summary>
///     Type queries for disposable values. A task is not a disposable value here,
///     because its disposal belongs to the caller that awaits it.
/// </summary>
internal static class DisposableTypes
{
    /// <summary>
    ///     Returns true when the type implements the disposable or async-disposable interface.
    /// </summary>
    internal static bool IsDisposable(
        ITypeSymbol type,
        INamedTypeSymbol? disposable,
        INamedTypeSymbol? asyncDisposable)
    {
        return !TaskTypes.IsTaskOrValueTask(type)
               && (TypeSymbols.Implements(type, disposable) || TypeSymbols.Implements(type, asyncDisposable));
    }
}
