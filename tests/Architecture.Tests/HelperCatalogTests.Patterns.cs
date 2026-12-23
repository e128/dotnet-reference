using System.Text.RegularExpressions;

namespace Architecture.Tests;

public sealed partial class HelperCatalogTests
{
    [GeneratedRegex(@"\w+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Identifier { get; }

    [GeneratedRegex(@"^\|\s*`\w+`\s*\|\s*(?<id>E128\d+)\s*\|", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RowOwner { get; }
}
