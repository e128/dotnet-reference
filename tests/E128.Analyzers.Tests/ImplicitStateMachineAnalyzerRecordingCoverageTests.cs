using System.Threading.Tasks;
using E128.Analyzers.Design;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ImplicitStateMachineAnalyzerRecordingCoverageTests
{
    [Theory]
    [InlineData("Verdict == null", true)]
    [InlineData("null == Verdict", true)]
    [InlineData("Verdict != null", false)]
    [InlineData("null != Verdict", false)]
    [Trait("Category", "CI")]
    public Task Reports_ForNestedBooleanReadAfterNullComparison(string condition, bool nullWhenTrue)
    {
        var whenTrue = nullWhenTrue ? "\"unjudged\"" : "Verdict!.IsConflict ? \"conflict\" : \"agree\"";
        var whenFalse = nullWhenTrue ? "Verdict!.IsConflict ? \"conflict\" : \"agree\"" : "\"unjudged\"";
        var code = $$"""
            sealed record {|E128218:Finding|}(Verdict? Verdict)
            {
                public string Status => {{condition}} ? {{whenTrue}} : {{whenFalse}};
            }

            sealed class Verdict
            {
                public bool IsConflict { get; set; }
            }
            """;

        return AnalyzerTestRunner.VerifyAsync<ImplicitStateMachineAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenNullGuardAndNestedBooleanReadUseDifferentObjects()
    {
        return AnalyzerTestRunner.VerifyAsync<ImplicitStateMachineAnalyzer>("""
            sealed class Finding
            {
                public Verdict? First { get; set; }
                public Verdict? Second { get; set; }

                public string Status => First is null
                    ? "none"
                    : Second!.IsConflict ? "conflict" : "agree";
            }

            sealed class Verdict
            {
                public bool IsConflict { get; set; }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForNullPatternsOnParametersAndOtherInstances()
    {
        return AnalyzerTestRunner.VerifyAsync<ImplicitStateMachineAnalyzer>("""
            sealed class Finding
            {
                public Verdict? Verdict { get; set; }

                public string Status(Finding other, Verdict? value)
                {
                    if (value is null) { return "missing"; }
                    if (value is not null) { _ = value.IsConflict; }
                    if (other.Verdict is null) { return "other"; }
                    if (other.Verdict is not null) { _ = other.Verdict.IsConflict; }
                    return "present";
                }
            }

            sealed class Verdict
            {
                public bool IsConflict { get; set; }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForNullableFieldTransitionsThroughRefLocals()
    {
        return AnalyzerTestRunner.VerifyAsync<ImplicitStateMachineAnalyzer>("""
            sealed class {|E128218:Adapter|}
            {
                private Watch? _watch;
                private bool _disposed;

                public void Start(Watch watch)
                {
                    ref Watch? current = ref _watch;
                    current = watch;
                }

                public void Stop()
                {
                    ref Watch? current = ref _watch;
                    current = null;
                }

                public void Dispose()
                {
                    _disposed = true;
                }

                public bool IsStopped()
                {
                    if (_disposed || _watch is null) { return true; }
                    return false;
                }
            }

            sealed class Watch { }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForNegatedRefLocalReadWithAnotherFlag()
    {
        return AnalyzerTestRunner.VerifyAsync<ImplicitStateMachineAnalyzer>("""
            sealed class {|E128218:Machine|}
            {
                private bool _a;
                private bool _b;
                private bool _c;
                private bool _d;

                public void SetA(bool value) { _a = value; }
                public void SetB(bool value) { _b = value; }
                public void SetC(bool value) { _c = value; }
                public void SetD(bool value) { _d = value; }

                public bool Ready()
                {
                    ref bool flag = ref _a;
                    if (!flag && _b) { return true; }
                    return false;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenRefReturnBranchesReturnTheSameField()
    {
        return AnalyzerTestRunner.VerifyAsync<ImplicitStateMachineAnalyzer>("""
            sealed class {|E128218:Machine|}
            {
                private bool _a;
                private bool _b;
                private bool _c;

                public ref bool A(bool first)
                {
                    if (first) { return ref _a; }
                    return ref _a;
                }

                public void Start() { A(true) = true; _b = false; }
                public void Stop() { A(false) = false; _b = true; _c = !_c; }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRefReturnsDoNotResolveToCandidateFields()
    {
        return AnalyzerTestRunner.VerifyAsync<ImplicitStateMachineAnalyzer>("""
            sealed class Machine
            {
                private readonly bool[] _items = new bool[1];
                private int _count;

                public ref bool Item() => ref _items[0];
                public ref int Count() => ref _count;

                public void Change()
                {
                    Item() = true;
                    Count() = 1;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenRefLocalIsReassignedToTheSameFieldAndUsedInCompoundWrite()
    {
        return AnalyzerTestRunner.VerifyAsync<ImplicitStateMachineAnalyzer>("""
            sealed class {|E128218:Machine|}
            {
                private bool _a;
                private bool _b;
                private bool _c;

                public void Change(bool value)
                {
                    ref bool flag = ref _a;
                    flag = ref _a;
                    flag |= value;
                    _b &= value;
                    _c |= value;
                }
            }
            """);
    }
}
