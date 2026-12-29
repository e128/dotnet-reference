using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ThreadStaticTypeInitializerWriteAnalyzerTests
{
    private const string Id = "E128324";

    private static AnalyzerTestOptions Options => new() { MarkupOptions = MarkupOptions.UseFirstDescriptor };

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<ThreadStaticTypeInitializerWriteAnalyzer>(code, options: Options);
    }

    [Theory]
    [InlineData("object", "new object()", DiagnosticSeverity.Warning)]
    [InlineData("object", "default", DiagnosticSeverity.Warning)]
    [InlineData("object", "null", DiagnosticSeverity.Warning)]
    [InlineData("int", "42", DiagnosticSeverity.Warning)]
    [InlineData("int", "default", DiagnosticSeverity.Warning)]
    [InlineData("int", "0", DiagnosticSeverity.Warning)]
    [InlineData("bool", "false", DiagnosticSeverity.Warning)]
    [InlineData("char", "'\\0'", DiagnosticSeverity.Warning)]
    [InlineData("int?", "null", DiagnosticSeverity.Warning)]
    [InlineData("object", "0", DiagnosticSeverity.Warning)]
    [Trait("Category", "CI")]
    public Task Reports_FieldInitializerWithSeverityFromTheValue(string type, string value, DiagnosticSeverity severity)
    {
        var code = $$"""
            using System;

            class Test
            {
                [ThreadStatic]
                private static {{type}} field {|#0:= {{value}}|};
            }
            """;

        return AnalyzerTestRunner.VerifyAsync<ThreadStaticTypeInitializerWriteAnalyzer>(
            code,
            new DiagnosticResult(Id, severity).WithLocation(0),
            Options);
    }

    [Theory]
    [InlineData("new object()", DiagnosticSeverity.Warning)]
    [InlineData("null", DiagnosticSeverity.Warning)]
    [Trait("Category", "CI")]
    public Task Reports_AutoPropertyInitializerWithSeverityFromTheValue(string value, DiagnosticSeverity severity)
    {
        var code = $$"""
            using System;

            class Test
            {
                [field: ThreadStatic]
                private static object Property { get; set; } {|#0:= {{value}}|};
            }
            """;

        return AnalyzerTestRunner.VerifyAsync<ThreadStaticTypeInitializerWriteAnalyzer>(
            code,
            new DiagnosticResult(Id, severity).WithLocation(0),
            Options);
    }

    private const string StaticConstructorWritesSource = """
            using System;

            class Test
            {
                [ThreadStatic]
                private static object field;

                [ThreadStatic]
                private static int count;

                [ThreadStatic]
                private static State state;

                [ThreadStatic]
                private static ReferenceState referenceState;

                [field: ThreadStatic]
                private static object Property { get; set; }

                [field: ThreadStatic]
                private static event EventHandler Changed;

                private static event EventHandler OtherChanged;

                private static object otherField;

                static Test()
                {
                    {|E128324:field = new object()|};
                    {|E128324:field ??= new object()|};
                    {|E128324:Property = new object()|};
                    {|E128324:count++|};
                    {|E128324:--count|};
                    {|E128324:(otherField, (field, count)) = (new object(), (new object(), 1))|};
                    {|E128324:Changed += OnChanged|};
                    {|E128324:Changed -= OnChanged|};
                    Initialize({|E128324:out field|});
                    {|E128324:state.Value = 1|};
                    referenceState.Value = 1;
                    OtherChanged += OnChanged;
                    otherField = new object();
                    Action lambda = () => field = new object();
                    void LocalFunction()
                    {
                        field = new object();
                    }
                }

                private Test()
                {
                    field = new object();
                }

                private static void OnChanged(object sender, EventArgs args)
                {
                }

                private static void Initialize(out object value)
                {
                    value = new object();
                }

                private struct State
                {
                    internal int Value;
                }

                private class ReferenceState
                {
                    internal int Value;
                }
            }
            """;

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WritesInTheStaticConstructor()
    {
        return VerifyAsync(StaticConstructorWritesSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheEventAttributeSitsInAnotherPartialDeclaration()
    {
        return AnalyzerTestRunner.VerifyAsync<ThreadStaticTypeInitializerWriteAnalyzer>(
            string.Empty,
            options: new AnalyzerTestOptions
            {
                MarkupOptions = MarkupOptions.UseFirstDescriptor,
                Sources =
                [
                    """
                    using System;

                    partial class Test
                    {
                        [field: ThreadStatic]
                        private static event EventHandler Changed;
                    }
                    """,
                    """
                    using System;

                    partial class Test
                    {
                        static Test()
                        {
                            {|E128324:Changed += OnChanged|};
                        }

                        private static void OnChanged(object sender, EventArgs args)
                        {
                        }
                    }
                    """
                ]
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_AssignmentInAStaticInitializer()
    {
        return VerifyAsync("""
            using System;

            class Test
            {
                [ThreadStatic]
                private static int field;

                private static int OtherField = {|E128324:field = 1|};

                private static int OtherProperty { get; } = {|E128324:field++|};

                private static Func<int> Deferred = () => field++;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenFieldIsNotStatic()
    {
        return VerifyAsync("""
            using System;

            class Test
            {
                [ThreadStatic]
                private object field = new object();

                static Test()
                {
                }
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
                private static object staticField = new object();

                static Test()
                {
                    staticField = new object();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAStaticMethodWritesTheField()
    {
        return VerifyAsync("""
            using System;

            class Test
            {
                [ThreadStatic]
                private static object field;

                internal static void Reset()
                {
                    field = null;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnotherTypeInitializerWritesTheField()
    {
        return VerifyAsync("""
            using System;

            class Holder
            {
                [ThreadStatic]
                internal static int Value;
            }

            class Other
            {
                static Other()
                {
                    Holder.Value = 1;
                }
            }
            """);
    }
}
