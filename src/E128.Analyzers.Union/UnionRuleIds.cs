namespace E128.Analyzers;

/// <summary>
///     Rule IDs for the union assembly. The union analyzers compile at Roslyn 5.12,
///     so the fixer assembly at 5.9 cannot reference their types. The fixer project
///     links this file, which keeps both sides on one constant and free of a literal.
/// </summary>
internal static class UnionRuleIds
{
    internal const string UnionSwitchDiscardArm = "E128220";

    internal const string UnionValueRead = "E128221";

    internal const string ExtensionIndexerOnArrayOrString = "E128433";

    internal const string DeferredExtensionIndexerLoop = "E128434";

    internal const string SwitchStatementMissingCase = "E128435";

    internal const string UnionSwitchNullArm = "E128436";

    internal const string UnionJsonClassifier = "E128437";
}
