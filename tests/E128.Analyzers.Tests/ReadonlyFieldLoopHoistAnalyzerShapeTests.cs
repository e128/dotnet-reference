using System;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ReadonlyFieldLoopHoistAnalyzerShapeTests
{
    private const string NameofLoop = """
        int Sum(int count)
        {
            var total = 0;
            for (var i = 0; i < count; i++)
            {
                total += _items[i];
                total += nameof(_items).Length;
            }

            return total;
        }
        """;

    private const string InvocationArguments = """
        static void Use(int value) { }

        void M(int count)
        {
            {|E128235:for (var i = 0; i < count; i++)
            {
                Use(_items[i]);
                System.Console.WriteLine(_items[i]);
            }|}
        }
        """;

    private const string KeywordField = """
        class C
        {
            private readonly int[] _class = new int[10];

            int Sum(int count)
            {
                var total = 0;
                {|E128235:for (int i = 0; i < count; i++)
                {
                    total += _class[i];
                }|}

                return total;
            }
        }
        """;

    private const string LowercaseField = """
        class C
        {
            private readonly int[] items = new int[10];

            int Sum(int count)
            {
                var total = 0;
                {|E128235:for (int i = 0; i < count; i++)
                {
                    total += items[i];
                }|}

                return total;
            }
        }
        """;

    private const string AccessorLoop = """
        int Total
        {
            get
            {
                var total = 0;
                {|E128235:for (int i = 0; i < _items.Length; i++)
                {
                    total += _items[i];
                }|}

                return total;
            }
        }
        """;

    private const string LocalFunctionInBody = """
        int Reads(int count)
        {
            var total = 0;
            {|E128235:for (int i = 0; i < count; i++)
            {
                int Local() { return _items[0]; }
                total += _items[i] + Local();
            }|}

            return total;
        }

        int OnlyLocalFunctionReads(int count)
        {
            var total = 0;
            for (int i = 0; i < count; i++)
            {
                int Local() { return _items[0]; }
                total += Local();
            }

            return total;
        }
        """;

    private const string SiblingLoops = """
        int Sum(int count)
        {
            var total = 0;
            foreach (var c in "ab") { _ = c; }
            {|E128235:for (int i = 0; i < count; i++) { total += _items[i]; }|}
            {|E128235:for (int j = 0; j < count; j++) { total += _items[j]; }|}
            {|E128235:for (int k = 0; k < count; k++) { total += _items[k]; }|}
            return total;
        }
        """;

    private static Task VerifyAsync(string members)
    {
        var code = "class C\n{\n    private readonly int[] _items = new int[10];\n\n" + members + "\n}\n";
        return AnalyzerTestRunner.VerifyAsync<ReadonlyFieldLoopHoistAnalyzer>(code);
    }

    private static string ExhaustedNamesSource()
    {
        var parameters = new StringBuilder("int count, int items");
        for (var suffix = 1; suffix <= 99; suffix++)
        {
            _ = parameters.Append(CultureInfo.InvariantCulture, $", int items{suffix}");
        }

        return "class C\n{\n    private readonly int[] _items = new int[10];\n\n    int Sum("
               + parameters
               + ")\n    {\n        var total = 0;\n"
               + "        for (var i = 0; i < count; i++)\n        {\n            total += _items[i];\n        }\n\n"
               + "        return total;\n    }\n}\n";
    }


    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLoopNamesTheFieldInNameof()
    {
        return VerifyAsync(NameofLoop);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheFieldIsAnArgumentOfAnotherInvocation()
    {
        return VerifyAsync(InvocationArguments);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheFieldNameIsAKeywordAfterTheUnderscore()
    {
        return AnalyzerTestRunner.VerifyAsync<ReadonlyFieldLoopHoistAnalyzer>(KeywordField);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheFieldNameStartsLowercase()
    {
        return AnalyzerTestRunner.VerifyAsync<ReadonlyFieldLoopHoistAnalyzer>(LowercaseField);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheLoopSitsInAPropertyAccessor()
    {
        return VerifyAsync(AccessorLoop);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Handles_ALocalFunctionInsideTheLoopBody()
    {
        return VerifyAsync(LocalFunctionInBody);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_EachOfSeveralSiblingLoops()
    {
        return VerifyAsync(SiblingLoops);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenEveryCandidateLocalNameIsTaken()
    {
        return AnalyzerTestRunner.VerifyAsync<ReadonlyFieldLoopHoistAnalyzer>(ExhaustedNamesSource());
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_NullContext_Throws()
    {
        var analyzer = new ReadonlyFieldLoopHoistAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }
}
