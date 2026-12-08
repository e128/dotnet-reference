using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ThreadStaticInstanceMemberAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<ThreadStaticInstanceMemberAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenInstanceFieldHasThreadStatic()
    {
        return VerifyAsync("""
            using System;

            class Test
            {
                [ThreadStatic]
                private object {|E128323:first|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_EveryDeclaratorOfAnInstanceField()
    {
        return VerifyAsync("""
            class Test
            {
                [global::System.ThreadStaticAttribute]
                private int {|E128323:second|}, {|E128323:third|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnAliasNamesTheAttribute()
    {
        return VerifyAsync("""
            using ThreadLocal = System.ThreadStaticAttribute;

            class Test
            {
                [ThreadLocal]
                private int {|E128323:aliased|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenInstanceAutoPropertyTargetsItsBackingField()
    {
        return VerifyAsync("""
            using System;

            class Test
            {
                [field: ThreadStatic]
                private object {|E128323:Property|} { get; set; } = new object();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenInstanceFieldLikeEventTargetsItsBackingField()
    {
        return VerifyAsync("""
            using System;

            class Test
            {
                [field: ThreadStatic]
                private event EventHandler {|E128323:First|};

                [field: global::System.ThreadStaticAttribute]
                private event EventHandler {|E128323:Second|}, {|E128323:Third|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMemberIsStatic()
    {
        return VerifyAsync("""
            using System;
            using ThreadLocal = System.ThreadStaticAttribute;

            class Test
            {
                [ThreadStatic]
                private static object field;

                [ThreadLocal]
                private static int aliasedField;

                [field: ThreadStatic]
                private static object Property { get; set; }

                [field: ThreadLocal]
                private static event EventHandler StaticEvent;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnotherAttributeShadowsTheName()
    {
        return VerifyAsync("""
            namespace Custom
            {
                class ThreadStaticAttribute : System.Attribute
                {
                }
            }

            class Test
            {
                [Custom.ThreadStatic]
                private object instanceField = new object();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenInstanceMembersCarryNoAttribute()
    {
        return VerifyAsync("""
            using System;

            class Test
            {
                private object instanceField;

                private object Property { get; set; }

                private event EventHandler Changed;
            }
            """);
    }
}
