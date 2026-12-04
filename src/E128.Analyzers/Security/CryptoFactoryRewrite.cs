using System.Collections.Immutable;

namespace E128.Analyzers.Security;

/// <summary>
///     The structured factory rewrite behind E128142. One implementation serves the diagnostic
///     message and the code fix, so the report and the fix cannot drift.
/// </summary>
internal sealed class CryptoFactoryRewrite
{
    internal CryptoFactoryRewrite(string baseTypeName, string factoryMember, ImmutableArray<bool> keepableArguments)
    {
        BaseTypeName = baseTypeName;
        FactoryMember = factoryMember;
        KeepableArguments = keepableArguments;
    }

    /// <summary>
    ///     The abstract factory type, or the empty string when no base name survives.
    /// </summary>
    internal string BaseTypeName { get; }

    /// <summary>
    ///     The factory member, always <c lang="csharp">Create</c>.
    /// </summary>
    internal string FactoryMember { get; }

    /// <summary>
    ///     One entry per reported argument, true when the factory keeps it.
    /// </summary>
    internal ImmutableArray<bool> KeepableArguments { get; }

    internal bool IsParameterless => KeepableArguments.Length is 0;

    /// <summary>
    ///     True when the fix can repair the shape: a parameterless creation with a base name, or a
    ///     creation whose single argument is a key size or a curve.
    /// </summary>
    internal bool IsRepairable => IsParameterless
        ? BaseTypeName.Length is not 0
        : KeepableArguments[0];
}
