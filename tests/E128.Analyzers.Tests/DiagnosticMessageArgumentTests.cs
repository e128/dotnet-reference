using System.Threading.Tasks;
using E128.Analyzers.Design;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

/// <summary>
///     A sweep over rules whose message takes format arguments. A markup expectation checks the
///     span only, so each test sets <see cref="AnalyzerTestOptions.MessageArguments" /> to pin the
///     arguments the rule passes.
/// </summary>
public sealed class DiagnosticMessageArgumentTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task SealedByDefault_NamesEachClass()
    {
        return AnalyzerTestRunner.VerifyAsync<SealedByDefaultAnalyzer>(
            """
            class Root { }
            class {|E128005:Mid|} : Root { }
            class {|E128005:Other|} : Root { }
            """,
            options: new AnalyzerTestOptions { MessageArguments = [["Mid"], ["Other"]] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task InCancellationToken_NamesTheParameter()
    {
        return AnalyzerTestRunner.VerifyAsync<InCancellationTokenAnalyzer>(
            """
            using System.Threading;
            class C
            {
                void M({|E128019:in CancellationToken cancellationToken|}) { }
            }
            """,
            options: new AnalyzerTestOptions { MessageArguments = [["cancellationToken"]] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task InRefStruct_NamesTheParameterAndType()
    {
        return AnalyzerTestRunner.VerifyAsync<InRefStructAnalyzer>(
            """
            using System;
            class C
            {
                void M({|E128021:in ReadOnlySpan<char> text|}) { }
            }
            """,
            options: new AnalyzerTestOptions { MessageArguments = [["text", "ReadOnlySpan<char>"]] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task MutableStaticReadonlyArray_NamesTheField()
    {
        return AnalyzerTestRunner.VerifyAsync<MutableStaticReadonlyArrayAnalyzer>(
            """
            using System;
            class C
            {
                private static readonly {|E128061:string[] Names = ["a", "b"]|};
            }
            """,
            options: new AnalyzerTestOptions { MessageArguments = [["Names"]] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReadonlyStructInitProperty_NamesThePropertyAndStruct()
    {
        return AnalyzerTestRunner.VerifyAsync<ReadonlyStructInitPropertyAnalyzer>(
            """
            public readonly struct Point
            {
                public int {|E128074:X|} { get; }
                public int {|E128074:Y|} { get; }
                public Point(int x, int y) { X = x; Y = y; }
            }
            """,
            options: new AnalyzerTestOptions { MessageArguments = [["X", "Point"], ["Y", "Point"]] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FlagsMemberValue_NamesTheEnumAndMember()
    {
        return AnalyzerTestRunner.VerifyAsync<FlagsMemberValueAnalyzer>(
            """
            [System.Flags]
            enum Permission
            {
                None = 0,
                Read = 1,
                Write = 2,
                {|E128246:Execute|} = 3
            }
            """,
            options: new AnalyzerTestOptions { MessageArguments = [["Permission", "Execute"]] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task MonthTimeSpan_QuotesTheDayCount()
    {
        return AnalyzerTestRunner.VerifyAsync<MonthTimeSpanAnalyzer>(
            """
            using System;

            class C
            {
                static DateTime M(DateTime date)
                {
                    date += {|E128197:TimeSpan.FromDays(30)|};
                    return date;
                }
            }
            """,
            options: new AnalyzerTestOptions { MessageArguments = [[30]] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task DateTimeDirectUse_NamesTheTypeAndMember()
    {
        return AnalyzerTestRunner.VerifyAsync<DateTimeDirectUseAnalyzer>(
            """
            using System;
            class C
            {
                void M()
                {
                    var x = {|E128003:DateTime.Now|};
                }
            }
            """,
            options: new AnalyzerTestOptions { MessageArguments = [["DateTime", "Now"]] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StaticNumericIncrement_NamesTheFieldAndOperator()
    {
        return AnalyzerTestRunner.VerifyAsync<StaticNumericIncrementAnalyzer>(
            """
            class C
            {
                private static int _counter;
                void M() { _counter{|E128087:++|}; }
            }
            """,
            options: new AnalyzerTestOptions { MessageArguments = [["_counter", "++"]] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task DuplicateJsonPropertyName_NamesBothMembersTheJsonNameAndTheType()
    {
        return AnalyzerTestRunner.VerifyAsync<DuplicateJsonPropertyNameAnalyzer>(
            """
            using System.Text.Json.Serialization;

            public sealed class Widget
            {
                [JsonPropertyName("id")]
                public int First { get; set; }

                [{|E128178:JsonPropertyName("id")|}]
                public int Second { get; set; }
            }
            """,
            options: new AnalyzerTestOptions { MessageArguments = [["Second", "First", "id", "Widget"]] });
    }
}
