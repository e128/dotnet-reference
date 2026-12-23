using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace CloneScan;

/// <summary>
///     Seeded detection cases. A renamed copy and an <see langword="internal" /> copy must match the
///     original. A body with a different call or literal must not, and a short body never counts.
/// </summary>
internal static class CloneSelfTests
{
    private const string Original = """
        static class A
        {
            private static bool DerivesFrom(ITypeSymbol? type, ITypeSymbol? baseType)
            {
                if (baseType is null) { return false; }
                for (var current = type; current is not null; current = current.BaseType)
                {
                    if (SymbolEqualityComparer.Default.Equals(current, baseType)) { return true; }
                }
                return false;
            }
        }
        """;

    private const string RenamedInternalCopy = """
        static class B
        {
            internal static bool InheritsType(ITypeSymbol? candidate, ITypeSymbol? target)
            {
                if (target is null) { return false; }
                for (var walk = candidate; walk is not null; walk = walk.BaseType)
                {
                    if (SymbolEqualityComparer.Default.Equals(walk, target)) { return true; }
                }
                return false;
            }
        }
        """;

    private const string DifferentCall = """
        static class C
        {
            private static bool IsOrImplements(ITypeSymbol? type, ITypeSymbol? baseType)
            {
                if (baseType is null) { return false; }
                for (var current = type; current is not null; current = current.ContainingType)
                {
                    if (SymbolEqualityComparer.Default.Equals(current, baseType)) { return true; }
                }
                return false;
            }
        }
        """;

    private const string Short = """
        static class D
        {
            private static IOperation Strip(IOperation o) { while (o is IConversionOperation c) { o = c.Operand; } return o; }
            private static IOperation Peel(IOperation p) { while (p is IConversionOperation k) { p = k.Operand; } return p; }
        }
        """;

    internal static CloneReport Run()
    {
        var groups = CloneBaseline.Group(
            CloneScanner.Scan("A.cs", Original, CancellationToken.None)
                .Concat(CloneScanner.Scan("B.cs", RenamedInternalCopy, CancellationToken.None))
                .Concat(CloneScanner.Scan("C.cs", DifferentCall, CancellationToken.None))
                .Concat(CloneScanner.Scan("D.cs", Short, CancellationToken.None)));
        var group = groups.Values.FirstOrDefault();
        var accepted = groups.ToImmutableDictionary(static pair => pair.Key, static pair => pair.Value.Length, StringComparer.Ordinal);

        var checks = new (bool Passed, string Name)[]
        {
            (groups.Count is 1, "one clone group"),
            (!group.IsDefault && group.Length is 2, "two members in the group"),
            (!group.IsDefault && group.Any(static m => m.Location.StartsWith("A.cs", StringComparison.Ordinal)), "the original is a member"),
            (!group.IsDefault && group.Any(static m => m.Location.StartsWith("B.cs", StringComparison.Ordinal)), "the renamed internal copy is a member"),
            (CloneBaseline.NewClones(groups, ImmutableDictionary<string, int>.Empty).Length is 1, "an empty baseline reports the group"),
            (CloneBaseline.NewClones(groups, accepted).IsEmpty, "an accepted group passes")
        };

        var failures = checks.Where(static check => !check.Passed).Select(static check => "clone-scan self-test failed: " + check.Name + "\n");
        var error = string.Concat(failures);
        return error.Length is 0
            ? new CloneReport(0, string.Create(CultureInfo.InvariantCulture, $"clone-scan self-test: {checks.Length} checks passed\n"), string.Empty)
            : new CloneReport(1, string.Empty, error);
    }
}
