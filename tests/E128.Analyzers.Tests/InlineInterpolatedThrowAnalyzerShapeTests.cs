using System;
using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class InlineInterpolatedThrowAnalyzerShapeTests
{
    private const string Throw = "throw new InvalidCastException($\"Bad value {int.MaxValue}\");";

    private const string NestedFunctions = """
        int M(int value)
        {
            Func<int, int> f = x =>
            {
                foreach (var c in "ab") { x++; }
                switch (x) { default: break; }
                return x;
            };
            int Local(int y) { while (y > 0) { y--; } return y; }
            if (value > 0) { return value; }
            {|E128401:THROW|}
        }
        """;

    private const string NoGuardMethod = """
        int M(int value)
        {
            STATEMENT
            if (value > 0) { return value; }
            THROW
        }
        """;

    private const string ManyStatements = """
        int M(int value)
        {
            value++; value++; value++; value++; value++; value++; value++; value++;
            if (value > 0) { return value; }
            THROW
        }
        """;

    private const string AttributedMethod = """
        ATTRIBUTE
        void M(int value)
        {
            THROW
        }
        """;

    private const string NonCreationThrows = """
        static Exception Create(string message) { return new Exception(message); }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void NotCreation(int value)
        {
            throw Create($"Bad {value}");
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void Rethrow(int value)
        {
            try { value++; }
            catch (FormatException) { throw; }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void InitializerOnly(int value)
        {
            throw new ArgumentException { HelpLink = $"Bad {value}" };
        }
        """;

    private const string LaterArguments = """
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void SecondArgument(int value)
        {
            {|E128401:throw new ArgumentException("message", $"param {value}");|}
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void NestedCall(int value)
        {
            {|E128401:throw new InvalidCastException(string.Concat($"a {value}", "b"));|}
        }
        """;

    private const string Boundaries = """
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void InLambda(int value)
        {
            Action action = () => { THROW };
            action();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void InFinally(int value)
        {
            try { value++; }
            finally { THROW }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void LocalFunctionInCatch(int value)
        {
            try { value++; }
            catch (FormatException)
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                void Local() { {|E128401:THROW|} }
                Local();
            }
        }
        """;

    private const string Accessor = """
        int Property
        {
            get
            {
                if (Environment.TickCount > 0) { return 1; }
                {|E128401:THROW|}
            }
        }
        """;

    private static Task VerifyAsync(string members)
    {
        var code = "using System;\nusing System.Runtime.CompilerServices;\n\nclass C\n{\n"
                   + members.Replace("THROW", Throw, StringComparison.Ordinal)
                   + "\n}\n";
        return AnalyzerTestRunner.VerifyAsync<InlineInterpolatedThrowAnalyzer>(code);
    }


    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLambdaAndLocalFunctionHideLoopsAndSwitches()
    {
        return VerifyAsync(NestedFunctions);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("for (var i = 0; i < value; i++) { value--; }")]
    [InlineData("foreach (var c in \"ab\") { value++; }")]
    [InlineData("while (value > 10) { value--; }")]
    [InlineData("do { value--; } while (value > 10);")]
    [InlineData("switch (value) { default: break; }")]
    [InlineData("value = value switch { _ => 1 };")]
    public Task Silent_WhenTheMethodLoopsOrSwitches(string statement)
    {
        return VerifyAsync(NoGuardMethod.Replace("STATEMENT", statement, StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheMethodHoldsMoreThanEightStatements()
    {
        return VerifyAsync(ManyStatements);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenNoReturnPrecedesTheThrow()
    {
        return VerifyAsync("""
            int M(int value)
            {
                if (value < 0) { THROW }
                return value;
            }

            int OnlyThrows(int value)
            {
                THROW
            }
            """);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("[Obsolete]")]
    [InlineData("[MethodImpl]")]
    [InlineData("[MethodImpl(MethodImplOptions.NoInlining)]")]
    [InlineData("[MethodImpl((short)8)]")]
    public Task Silent_WhenTheAttributeDoesNotRequestAggressiveInlining(string attribute)
    {
        return VerifyAsync(AttributedMethod.Replace("ATTRIBUTE", attribute, StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenShortMethodImplConstructorRequestsAggressiveInlining()
    {
        return VerifyAsync("""
            [MethodImpl((short)256)]
            void M(int value)
            {
                {|E128401:THROW|}
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheThrownExpressionIsNotAnInterpolatedCreation()
    {
        return VerifyAsync(NonCreationThrows);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenALaterArgumentHoldsTheInterpolation()
    {
        return VerifyAsync(LaterArguments);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Handles_LambdaFinallyAndLocalFunctionBoundaries()
    {
        return VerifyAsync(Boundaries);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAPropertyGetterHasAnEarlierReturn()
    {
        return VerifyAsync(Accessor);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_NullContext_Throws()
    {
        var analyzer = new InlineInterpolatedThrowAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }
}
