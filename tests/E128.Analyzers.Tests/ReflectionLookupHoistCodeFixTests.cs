using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ReflectionLookupHoistCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<ReflectionLookupInLoopAnalyzer, ReflectionLookupHoistCodeFixProvider>(source, fixedCode);
    }

    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<ReflectionLookupInLoopAnalyzer, ReflectionLookupHoistCodeFixProvider>(source);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ForeachLookup_HoistsIntoALocal()
    {
        return VerifyFixAsync(
            """
            using System.Collections.Generic;
            class C
            {
                void M(IReadOnlyList<object> items)
                {
                    foreach (object item in items)
                    {
                        if ({|E128207:typeof(C).GetMethod("Sum")|} is null)
                        {
                            continue;
                        }
                    }
                }
            }
            """,
            """
            using System.Collections.Generic;
            class C
            {
                void M(IReadOnlyList<object> items)
                {
                    var getMethod = typeof(C).GetMethod("Sum");
                    foreach (object item in items)
                    {
                        if (getMethod is null)
                        {
                            continue;
                        }
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task WhileLookup_HoistsBeforeTheLoop()
    {
        return VerifyFixAsync(
            """
            using System;
            class C
            {
                void M(Type type, int count)
                {
                    var i = 0;
                    while (i < count)
                    {
                        var method = {|E128207:type.GetMethod("M")|};
                        Console.WriteLine(method);
                        i++;
                    }
                }
            }
            """,
            """
            using System;
            class C
            {
                void M(Type type, int count)
                {
                    var i = 0;
                    var getMethod = type.GetMethod("M");
                    while (i < count)
                    {
                        var method = getMethod;
                        Console.WriteLine(method);
                        i++;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheLoopReassignsAReadLocal()
    {
        return VerifyNoFixAsync(
            """
            using System;
            using System.Collections.Generic;
            class C
            {
                void M(IReadOnlyList<object> items)
                {
                    var type = typeof(C);
                    foreach (object item in items)
                    {
                        Swap(out type);
                        if ({|E128207:type.GetMethod("M")|} is null)
                        {
                            continue;
                        }
                    }
                }

                static void Swap(out Type value)
                {
                    value = typeof(C);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheLookupResultIsDiscarded()
    {
        return VerifyNoFixAsync(
            """
            using System.Collections.Generic;
            class C
            {
                void M(IReadOnlyList<object> items)
                {
                    foreach (object item in items)
                    {
                        {|E128207:typeof(C).GetProperty("Length")|};
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheLoopAssignsAMemberOfAReadObject()
    {
        return VerifyNoFixAsync(
            """
            using System;
            using System.Collections.Generic;
            class Holder
            {
                public Type Target = typeof(C);
            }

            class C
            {
                void M(IReadOnlyList<Type> types, Holder holder)
                {
                    foreach (Type type in types)
                    {
                        holder.Target = type;
                        if ({|E128207:holder.Target.GetMethod("M")|} is null)
                        {
                            continue;
                        }
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheLookupReadsAPatternVariableDeclaredInTheLoop()
    {
        return VerifyNoFixAsync(
            """
            using System;
            using System.Collections.Generic;
            class C
            {
                void M(IReadOnlyList<object> items)
                {
                    foreach (object item in items)
                    {
                        if (item is Type type && {|E128207:type.GetMethod("M")|} is null)
                        {
                            continue;
                        }
                    }
                }
            }
            """);
    }
}
