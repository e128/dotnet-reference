using System.Threading.Tasks;
using E128.Analyzers.Unsafe;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class StaticReadonlyReflectionWriteAdditionalBranchTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForPublicLookupAndAssignedLocal()
    {
        return AnalyzerTestRunner.VerifyAsync<StaticReadonlyReflectionWriteAnalyzer>("""
            using System.Reflection;

            class C
            {
                public static readonly int Value = 1;

                void Direct()
                {
                    {|E128254:typeof(C).GetField(nameof(Value))?.SetValue(null, 2)|};
                }

                void Assigned()
                {
                    FieldInfo field = null;
                    field = typeof(C).GetField(nameof(Value));
                    {|E128254:field.SetValue(null, 2)|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForMissingFieldIncompatibleFlagsAndNullReceiver()
    {
        return AnalyzerTestRunner.VerifyAsync<StaticReadonlyReflectionWriteAnalyzer>("""
            using System.Reflection;

            class C
            {
                public static readonly int Value = 1;

                void Set()
                {
                    typeof(C).GetField("Missing")?.SetValue(null, 2);
                    typeof(C).GetField(nameof(Value), BindingFlags.NonPublic | BindingFlags.Static)?.SetValue(null, 2);
                    FieldInfo field = null;
                    field?.SetValue(null, 2);
                }
            }
            """);
    }
}
