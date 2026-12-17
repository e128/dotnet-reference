using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ReflectionLookupWideningCodeFixTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task ForeachGetGenericArguments_HoistsIntoALocal()
    {
        return CodeFixTestRunner.RunAsync<ReflectionLookupInLoopAnalyzer, ReflectionLookupHoistCodeFixProvider>(
            """
            using System;
            using System.Collections.Generic;

            class C
            {
                void M(IReadOnlyList<object> items)
                {
                    foreach (object item in items)
                    {
                        var arguments = {|E128207:typeof(C).GetGenericArguments()|};
                        Console.WriteLine(arguments);
                    }
                }
            }
            """,
            """
            using System;
            using System.Collections.Generic;

            class C
            {
                void M(IReadOnlyList<object> items)
                {
                    var getGenericArguments = typeof(C).GetGenericArguments();
                    foreach (object item in items)
                    {
                        var arguments = getGenericArguments;
                        Console.WriteLine(arguments);
                    }
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }
}
