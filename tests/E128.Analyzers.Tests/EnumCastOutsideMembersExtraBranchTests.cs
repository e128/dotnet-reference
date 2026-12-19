using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class EnumCastOutsideMembersExtraBranchTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForConstantsOutsideUnsignedEnums()
    {
        return AnalyzerTestRunner.VerifyAsync<EnumCastOutsideMembersAnalyzer>("""
            enum Small : byte { A = 1, B = 2 }

            enum Mid : ushort { A = 1, B = 2 }

            enum Wide : uint { A = 1, B = 2 }

            enum Huge : ulong { A = 1, B = 2 }

            class C
            {
                void M()
                {
                    _ = {|E128245:(Small)200|};
                    _ = {|E128245:(Mid)200|};
                    _ = {|E128245:(Wide)200|};
                    _ = {|E128245:(Huge)200|};
                    _ = (Small)2;
                    _ = (Mid)2;
                    _ = (Wide)2;
                    _ = (Huge)2;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Handles_UnsignedMembersAtTheTopOfTheRange()
    {
        return AnalyzerTestRunner.VerifyAsync<EnumCastOutsideMembersAnalyzer>("""
            enum Big : ulong { Max = ulong.MaxValue }

            enum Mask : uint { High = 0x80000000 }

            class C
            {
                void M()
                {
                    _ = (Big)ulong.MaxValue;
                    _ = (Mask)0x80000000;
                    _ = {|E128245:(Mask)0x40000000|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheConstantCannotBeNormalized()
    {
        return AnalyzerTestRunner.VerifyAsync<EnumCastOutsideMembersAnalyzer>("""
            enum Level : byte { Low, High }

            enum Status { None, Ready }

            class C
            {
                void M()
                {
                    _ = unchecked((Level)(-1));
                    _ = unchecked((Status)18446744073709551615UL);
                    _ = (Status)'a';
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Handles_SignedAndWideUnderlyingTypes()
    {
        return AnalyzerTestRunner.VerifyAsync<EnumCastOutsideMembersAnalyzer>("""
            enum Sig : sbyte { Neg = -1, Pos = 1 }

            enum Wide : long { Big = 5000000000L }

            class C
            {
                void M()
                {
                    _ = (Sig)(-1);
                    _ = {|E128245:(Sig)(-2)|};
                    _ = (Wide)5000000000L;
                    _ = {|E128245:(Wide)6000000000L|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Handles_FloatingPointConstants()
    {
        return AnalyzerTestRunner.VerifyAsync<EnumCastOutsideMembersAnalyzer>("""
            enum Status { None, Ready, Busy }

            class C
            {
                void M()
                {
                    _ = {|E128245:(Status)7.0|};
                    _ = (Status)2.0;
                }
            }
            """);
    }
}
