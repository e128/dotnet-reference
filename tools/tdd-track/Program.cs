#!/usr/bin/env dotnet
#:property PublishAot=false

using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace E128.Tools.TddTrack;

internal static partial class Program
{
    private const int FailureSummaryLimit = 240;
    private const int ClassifyArgumentCount = UsageExitCode;
    private const int UsageExitCode = 2;

    private static int Main(string[] args)
    {
        if (args.Length is 0)
        {
            PrintUsage();
            return UsageExitCode;
        }

        switch (args[0])
        {
            case "classify" when args.Length is ClassifyArgumentCount:
                return ClassifyCommand(args[1]);
            case "self-test":
                return SelfTestCommand();
            case "-h":
            case "--help":
                PrintUsage();
                return 0;
            default:
                Console.Error.WriteLine($"Unknown command: {args[0]}");
                PrintUsage();
                return UsageExitCode;
        }
    }

    private static void PrintUsage()
    {
        Console.Error.WriteLine("Usage: tdd-track classify INPUT.json");
        Console.Error.WriteLine("       tdd-track self-test");
    }

    private static int ClassifyCommand(string path)
    {
        if (!File.Exists(path))
        {
            Console.Error.WriteLine($"Missing input file: {path}");
            return 1;
        }

        JsonNode? input;
        try
        {
            using var stream = File.OpenRead(path);
            input = JsonNode.Parse(stream);
        }
        catch (JsonException exception)
        {
            Console.Error.WriteLine($"Invalid JSON: {exception.Message}");
            return 1;
        }

        var output = Classify(input);
        Console.Out.WriteLine(output.ToJsonString(SerializerOptions));
        return 0;
    }

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    internal static JsonArray Classify(JsonNode? input)
    {
        var context = Context.Read(input);
        var output = new JsonArray();
        foreach (var node in context.Results)
        {
            if (node is JsonObject result)
            {
                output.Add(ClassifyOne(result, context));
            }
        }

        return output;
    }

    private sealed record Context(
        JsonArray Results,
        JsonObject? Tests,
        JsonObject? Files,
        int ProductionChangeCount,
        int TestChangeCount)
    {
        internal static Context Read(JsonNode? input)
        {
            var registry = input?["registry"] as JsonObject;
            var changes = input?["changes"] as JsonObject;
            return new Context(
                ReadResults(input),
                Child(registry, "tests"),
                Child(registry, "files"),
                Count(changes, "prod"),
                Count(changes, "tests"));
        }

        private static JsonArray ReadResults(JsonNode? input)
        {
            return input?["results"] as JsonArray ?? [];
        }

        private static JsonObject? Child(JsonObject? parent, string name)
        {
            return parent?[name] as JsonObject;
        }

        private static int Count(JsonObject? parent, string name)
        {
            return (parent?[name] as JsonArray)?.Count ?? 0;
        }
    }

    private static JsonObject ClassifyOne(JsonObject result, Context context)
    {
        var testFile = Text(result, "test_file");
        var testName = Text(result, "test_name");
        var outcome = Text(result, "outcome");
        var message = Text(result, "message");
        var kind = FailureKind(message + "\n" + Text(result, "stack"));
        var entry = FindEntry(context.Tests, testFile, testName);
        var origin = Origin(entry, context.Files, testFile);
        var verified = IsVerified(entry);
        var (classification, reason) = Decide(
            outcome, kind, verified, context.ProductionChangeCount, context.TestChangeCount);
        var failureKind = string.Equals(outcome, "Failed", StringComparison.Ordinal) ? kind : "none";

        return new JsonObject
        {
            ["test_file"] = testFile.Length is 0 ? null : testFile,
            ["test_name"] = testName,
            ["method_name"] = Text(result, "method_name"),
            ["class_name"] = Text(result, "class_name"),
            ["outcome"] = outcome,
            ["classification"] = classification,
            ["reason"] = reason,
            ["failure_kind"] = failureKind,
            ["origin"] = origin,
            ["verified_baseline"] = verified,
            ["first_green_commit"] = entry?["first_green_commit"]?.DeepClone(),
            ["failure_summary"] = new JsonObject
            {
                ["kind"] = failureKind,
                ["message"] = Truncate(FirstLine(message)),
            },
        };
    }

    internal static (string Classification, string Reason) Decide(
        string outcome,
        string failureKind,
        bool verified,
        int productionChangeCount,
        int testChangeCount)
    {
        if (string.Equals(outcome, "Passed", StringComparison.Ordinal))
        {
            return ("passed", "passed");
        }

        if (!string.Equals(outcome, "Failed", StringComparison.Ordinal))
        {
            return ("not_passed", "outcome_not_passed");
        }

        if (string.Equals(failureKind, "environment", StringComparison.Ordinal))
        {
            return ("harness_or_env_error", "environment_failure");
        }

        if (!verified)
        {
            return ("unverified_red", "no_verified_baseline");
        }

        if (productionChangeCount is 0 && testChangeCount > 0)
        {
            return ("harness_or_env_error", "test_only_change");
        }

        if (productionChangeCount > 0)
        {
            return ("confirmed_regression", "production_change_with_behavior_failure");
        }

        return ("harness_or_env_error", "no_production_change");
    }

    internal static string FailureKind(string text)
    {
        if (AssertionRegex.IsMatch(text))
        {
            return "assertion";
        }

        return EnvironmentRegex.IsMatch(text) ? "environment" : "behavior";
    }

    private static bool IsVerified(JsonNode? entry)
    {
        return entry?["verified_baseline"] is JsonValue value
            && value.GetValueKind() is JsonValueKind.True;
    }

    private static string Origin(JsonNode? entry, JsonObject? files, string testFile)
    {
        if (Text(entry, "origin") is { Length: > 0 } entryOrigin)
        {
            return entryOrigin;
        }

        var fileOrigin = Text(files?[testFile], "origin");
        return fileOrigin.Length > 0 ? fileOrigin : "human-written";
    }

    private static JsonNode? FindEntry(JsonObject? tests, string testFile, string testName)
    {
        if (tests is null)
        {
            return null;
        }

        var exact = tests[testFile + "::" + testName];
        if (exact is not null)
        {
            return exact;
        }

        var suffix = "::" + testName;
        foreach (var pair in tests)
        {
            if (pair.Key.EndsWith(suffix, StringComparison.Ordinal))
            {
                return pair.Value;
            }
        }

        return null;
    }

    private static string Text(JsonNode? node, string name)
    {
        return node is JsonObject obj
               && obj[name] is JsonValue value
               && value.GetValueKind() is JsonValueKind.String
            ? value.GetValue<string>()
            : string.Empty;
    }

    private static string FirstLine(string text)
    {
        var newline = text.IndexOf('\n', StringComparison.Ordinal);
        return newline < 0 ? text : text[..newline];
    }

    private static string Truncate(string text)
    {
        var runes = text.EnumerateRunes().Take(FailureSummaryLimit).Select(static rune => rune.ToString());
        return string.Concat(runes);
    }

    private static int SelfTestCommand()
    {
        var failures = CheckDecideCases() + CheckKindCases();
        if (failures > 0)
        {
            return 1;
        }

        Console.Out.WriteLine("✓ self-test passed");
        return 0;
    }

    private static int CheckDecideCases()
    {
        (string Classification, string Reason)[] expected =
        [
            ("passed", "passed"),
            ("not_passed", "outcome_not_passed"),
            ("harness_or_env_error", "environment_failure"),
            ("unverified_red", "no_verified_baseline"),
            ("confirmed_regression", "production_change_with_behavior_failure"),
            ("harness_or_env_error", "test_only_change"),
            ("harness_or_env_error", "no_production_change"),
        ];
        (string Classification, string Reason)[] actual =
        [
            Decide("Passed", "assertion", false, 0, 0),
            Decide("Skipped", "assertion", true, 1, 0),
            Decide("Failed", "environment", true, 1, 0),
            Decide("Failed", "assertion", false, 1, 0),
            Decide("Failed", "behavior", true, 1, 0),
            Decide("Failed", "assertion", true, 0, 1),
            Decide("Failed", "assertion", true, 0, 0),
        ];

        var failures = 0;
        if (actual.Length != expected.Length)
        {
            Console.Error.WriteLine("case count mismatch");
            failures++;
        }

        foreach (var (want, got) in expected.Zip(actual))
        {
            if (want != got)
            {
                Console.Error.WriteLine(
                    $"expected {want.Classification}/{want.Reason}, got {got.Classification}/{got.Reason}");
                failures++;
            }
        }

        return failures;
    }

    private static int CheckKindCases()
    {
        (string Kind, string Sample)[] cases =
        [
            ("assertion", "Assert.Equal() Failure"),
            ("assertion", "Xunit.Sdk.EqualException: failed"),
            ("environment", "System.TimeoutException: timed out"),
            ("environment", "error CS0001: bad"),
            ("environment", "Moq.MockException: setup"),
            ("behavior", "Index was outside the bounds of the array."),
        ];

        var failures = 0;
        foreach (var (kind, sample) in cases)
        {
            var actualKind = FailureKind(sample);
            if (!string.Equals(actualKind, kind, StringComparison.Ordinal))
            {
                Console.Error.WriteLine($"kind: expected {kind}, got {actualKind} for {sample}");
                failures++;
            }
        }

        return failures;
    }

    [GeneratedRegex(@"Assert\.[A-Za-z0-9.]+\(\) Failure|Xunit\.Sdk\.[A-Za-z0-9_]+Exception|^Assert\.|\bExpected:|\bActual:", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AssertionRegex { get; }

    [GeneratedRegex(@"TimeoutException|TaskCanceledException|OperationCanceledException|timed? ?out|SocketException|HttpRequestException|connection refused|no such host|Could not load file or assembly|FileNotFoundException|TypeLoadException|MissingMethodException|MissingFieldException|DllNotFoundException|BadImageFormatException|OutOfMemoryException|StackOverflowException|MockException|Moq\.|NSubstitute|AutoFixture|fixture|threw in its constructor|constructor parameters did not have matching|IAsyncLifetime|Exception during test discovery|test host|active test run was aborted|CS[0-9]{4}|MSB[0-9]{4}|build failed|compilation error", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex EnvironmentRegex { get; }
}
