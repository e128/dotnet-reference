using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class UseAfterDisposeArgumentShapeTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForAMemberReadWrappedInAnArgument()
    {
        return AnalyzerTestRunner.VerifyAsync<UseAfterDisposeAnalyzer>("""
            using System;
            using System.Collections.Generic;
            sealed class Res : IDisposable
            {
                public int Value;
                public void Dispose() { }
            }
            class C
            {
                static void Consume(long value) { }
                void Parenthesized()
                {
                    var res = new Res();
                    res.Dispose();
                    Consume(({|E128162:res|}.Value));
                }
                void Cast()
                {
                    var res = new Res();
                    res.Dispose();
                    Consume((long){|E128162:res|}.Value);
                }
                void Constructor()
                {
                    var res = new Res();
                    res.Dispose();
                    var list = new List<int>({|E128162:res|}.Value);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheDisposeCallHasNoLocalIdentifierReceiver()
    {
        return AnalyzerTestRunner.VerifyAsync<UseAfterDisposeAnalyzer>("""
            using System;
            sealed class Res : IDisposable
            {
                public int Value;
                public void Close() { }
                public void Dispose() { }
            }
            class C
            {
                private readonly Res _field = new();
                static Res Create() => new();
                void M(bool flag)
                {
                    this._field.Dispose();
                    var fieldValue = _field.Value;
                    Create().Dispose();
                    var res = new Res();
                    res.Close();
                    var closedValue = res.Value;
                    if (flag)
                    {
                        res.Dispose();
                    }
                    var laterValue = res.Value;
                }
            }
            """);
    }
}
