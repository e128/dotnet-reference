using System;
using System.Collections.Immutable;

namespace E128.Analyzers;

/// <summary>
///     The service collection registration method names that the DI rules and their fixes read. One
///     set keeps a rule and its fix on the same methods.
/// </summary>
internal static class DiRegistrationNames
{
    /// <summary>
    ///     The three lifetime registration methods: <c lang="csharp">AddSingleton</c>,
    ///     <c lang="csharp">AddScoped</c>, and <c lang="csharp">AddTransient</c>.
    /// </summary>
    internal static readonly ImmutableHashSet<string> Lifetimes =
        ImmutableHashSet.Create(StringComparer.Ordinal, "AddSingleton", "AddScoped", "AddTransient");
}
