#:property PublishAot=false
#:package CsCheck

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using CsCheck;

namespace SemverCompare;

internal static partial class Program
{
    private const int MaxPart = 9;
    private const int FailureExitCode = 1;
    private const int UsageExitCode = 2;
    private const int CompareArgumentCount = 3;
    private const int LeftArgument = 1;
    private const int RightArgument = 2;


    private static readonly ImmutableArray<(string Left, string Right, int Expected)> SelfTests =
    [
        ("1.0.0", "1.0.0", 0),
        ("2.0.0", "1.9.9", 1),
        ("1.9.9", "2.0.0", -1),
        ("1.0.0-alpha", "1.0.0", -1),
        ("1.0.0", "1.0.0-alpha", 1),
        ("1.0.0-alpha", "1.0.0-alpha.1", -1),
        ("1.0.0-alpha.1", "1.0.0-alpha.beta", -1),
        ("1.0.0-beta.2", "1.0.0-beta.11", -1),
        ("1.0.0-rc.1", "1.0.0-beta.11", 1),
        ("1.0.0+build.5", "1.0.0+build.7", 0),
        ("3.21.2", "3.21.2+build", 0),
        ("10.0.0", "9.9.9", 1),
        ("1.0.0-alpha-1", "1.0.0-alpha-2", -1),
    ];

    private static readonly ImmutableArray<string> Invalid =
    [
        "01.0.0",
        "1.00.0",
        "1.0.00",
        "1.0.0-01",
        "1.0",
        "v1.0.0",

        string.Empty,
    ];

    private static int Main(string[] args)
    {
        if (args.Length is 0)
        {
            Console.Error.WriteLine(Usage);
            return UsageExitCode;
        }

        return args[0] switch
        {
            "compare" => CompareCommand(args),
            "self-test" => RunSelfTests(),
            "prop-test" => RunProperties(),
            _ => Unknown(args[0]),
        };
    }

    private const string Usage = """
        usage: semver-compare compare LEFT RIGHT
               semver-compare self-test
               semver-compare prop-test
        """;

    private static int Unknown(string command)
    {
        Console.Error.WriteLine(Invariant($"unknown command: {command}"));
        Console.Error.WriteLine(Usage);
        return UsageExitCode;
    }

    private static int CompareCommand(string[] args)
    {
        if (args.Length is not CompareArgumentCount)
        {
            Console.Error.WriteLine(Usage);
            return UsageExitCode;
        }

        if (!TryCompare(args[LeftArgument], args[RightArgument], out var order))
        {
            Console.Error.WriteLine(Invariant($"not semver: {args[LeftArgument]} or {args[RightArgument]}"));
            return FailureExitCode;
        }

        Console.WriteLine(Invariant($"{order}"));
        return 0;
    }

    internal static bool TryCompare(string left, string right, out int order)
    {
        order = 0;
        if (!TryParse(left, out var coreA, out var preA) || !TryParse(right, out var coreB, out var preB))
        {
            return false;
        }

        order = CompareVersions(coreA, preA, coreB, preB);
        return true;
    }

    private static int CompareVersions(string[] coreA, string[] preA, string[] coreB, string[] preB)
    {
        foreach (var (left, right) in coreA.Zip(coreB))
        {
            var difference = CompareNumeric(left, right);
            if (difference is not 0)
            {
                return difference;
            }
        }

        if (preA.Length is 0 || preB.Length is 0)
        {
            return CompareReleasePresence(preA, preB);
        }

        return ComparePreRelease(preA, preB);
    }

    private static int CompareReleasePresence(string[] left, string[] right)
    {
        if (left.Length is 0 && right.Length is 0)
        {
            return 0;
        }

        return left.Length is 0 ? 1 : -1;
    }

    private static int ComparePreRelease(string[] left, string[] right)
    {
        var limit = Math.Min(left.Length, right.Length);
        for (var index = 0; index < limit; index++)
        {
            if (string.Equals(left[index], right[index], StringComparison.Ordinal))
            {
                continue;
            }

            return CompareIdentifier(left[index], right[index]);
        }

        return left.Length.CompareTo(right.Length);
    }

    private static int CompareIdentifier(string left, string right)
    {
        if (IsNumeric(left) && IsNumeric(right))
        {
            return CompareNumeric(left, right);
        }

        if (IsNumeric(left))
        {
            return -1;
        }

        if (IsNumeric(right))
        {
            return 1;
        }

        return string.CompareOrdinal(left, right) > 0 ? 1 : -1;
    }

    private static int CompareNumeric(string left, string right)
    {
        if (left.Length != right.Length)
        {
            return left.Length > right.Length ? 1 : -1;
        }

        return string.CompareOrdinal(left, right) switch
        {
            > 0 => 1,
            < 0 => -1,
            _ => 0,
        };
    }

    private static bool IsNumeric(string value)
    {
        return value.Length > 0 && value.All(char.IsAsciiDigit);
    }

    internal static bool TryParse(string text, out string[] core, out string[] preRelease)
    {
        core = [];
        preRelease = [];
        var match = SemverPattern.Match(text);
        if (!match.Success)
        {
            return false;
        }

        core = [match.Groups["major"].Value, match.Groups["minor"].Value, match.Groups["patch"].Value];
        var preGroup = match.Groups["pre"].Value;
        preRelease = preGroup.Length is 0 ? [] : preGroup.Split('.');

        return !Array.Exists(core, HasLeadingZero) && !Array.Exists(preRelease, HasLeadingZero);
    }

    private static bool HasLeadingZero(string identifier)
    {
        return identifier.Length > 1 && identifier[0] is '0' && char.IsAsciiDigit(identifier[1]);
    }

    [GeneratedRegex(@"^(?<major>[0-9]+)\.(?<minor>[0-9]+)\.(?<patch>[0-9]+)(?:-(?<pre>[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?$", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex SemverPattern { get; }

    private static int RunSelfTests()
    {
        var failures = 0;
        foreach (var (left, right, expected) in SelfTests)
        {
            if (!TryCompare(left, right, out var order) || order != expected)
            {
                failures++;
                Console.WriteLine(Invariant($"FAIL {left} vs {right}: expected {expected}"));
            }
        }

        foreach (var value in Invalid)
        {
            if (TryParse(value, out _, out _))
            {
                failures++;
                Console.WriteLine(Invariant($"FAIL '{value}' should not parse"));
            }
        }

        if (failures is not 0)
        {
            Console.Error.WriteLine(Invariant($"{failures} cases failed"));
            return FailureExitCode;
        }

        Console.WriteLine("All self-test cases passed.");
        return 0;
    }

    private static int RunProperties()
    {
        var part = Gen.Int.Select(static value => (value & MaxPart).ToString(CultureInfo.InvariantCulture));
        var version = part.Select(part, part, static (first, second, third) => $"{first}.{second}.{third}");

        version.Sample(static value =>
        {
            _ = TryCompare(value, value, out var order);
            return order is 0;
        });

        version.Select(version).Sample(static pair =>
        {
            _ = TryCompare(pair.Item1, pair.Item2, out var forward);
            _ = TryCompare(pair.Item2, pair.Item1, out var backward);
            return forward == -backward;
        });

        version.Sample(static value =>
        {
            _ = TryCompare(value, value + "+build.1", out var order);
            return order is 0;
        });

        version.Sample(static value =>
        {
            _ = TryCompare(value, value + "-alpha", out var order);
            return order is 1;
        });

        Console.WriteLine("All property cases passed.");
        return 0;
    }

    private static string Invariant(FormattableString value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }


}
