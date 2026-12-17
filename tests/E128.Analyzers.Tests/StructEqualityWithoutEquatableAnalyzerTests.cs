using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class StructEqualityWithoutEquatableAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenInstanceEqualsUsesValueTypeEquals()
    {
        return AnalyzerTestRunner.VerifyAsync<StructEqualityWithoutEquatableAnalyzer>("""
            struct Key
            {
                public int Value;
            }

            class C
            {
                bool M(Key a, Key b)
                {
                    return {|E128399:a.Equals(b)|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenStaticObjectEqualsComparesStructs()
    {
        return AnalyzerTestRunner.VerifyAsync<StructEqualityWithoutEquatableAnalyzer>("""
            struct Key
            {
                public int Value;
            }

            class C
            {
                bool M(Key a, Key b)
                {
                    return {|E128399:object.Equals(a, b)|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenEqualityOperatorComparesStructs()
    {
        return AnalyzerTestRunner.VerifyAsync<StructEqualityWithoutEquatableAnalyzer>("""
            struct Key
            {
                public int Value;

                public static bool operator ==(Key left, Key right) => left.Value == right.Value;

                public static bool operator !=(Key left, Key right) => left.Value != right.Value;

                public override bool Equals(object? obj) => obj is Key other && Value == other.Value;

                public override int GetHashCode() => Value;
            }

            class C
            {
                bool M(Key a, Key b)
                {
                    return {|E128399:a == b|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenListContainsComparesStructs()
    {
        return AnalyzerTestRunner.VerifyAsync<StructEqualityWithoutEquatableAnalyzer>("""
            using System.Collections.Generic;

            struct Key
            {
                public int Value;
            }

            class C
            {
                bool M(List<Key> keys, Key key)
                {
                    return {|E128399:keys.Contains(key)|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenListIndexOfComparesStructs()
    {
        return AnalyzerTestRunner.VerifyAsync<StructEqualityWithoutEquatableAnalyzer>("""
            using System.Collections.Generic;

            struct Key
            {
                public int Value;
            }

            class C
            {
                int M(List<Key> keys, Key key)
                {
                    return {|E128399:keys.IndexOf(key)|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenEnumerableContainsComparesStructs()
    {
        return AnalyzerTestRunner.VerifyAsync<StructEqualityWithoutEquatableAnalyzer>("""
            using System.Collections.Generic;
            using System.Linq;

            struct Key
            {
                public int Value;
            }

            class C
            {
                bool M(IEnumerable<Key> keys, Key key)
                {
                    return {|E128399:Enumerable.Contains(keys, key)|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenStructImplementsEquatable()
    {
        return AnalyzerTestRunner.VerifyAsync<StructEqualityWithoutEquatableAnalyzer>("""
            using System;
            using System.Collections.Generic;

            struct Key : IEquatable<Key>
            {
                public int Value;

                public bool Equals(Key other) => Value == other.Value;

                public override bool Equals(object? obj) => obj is Key other && Equals(other);

                public override int GetHashCode() => Value;
            }

            class C
            {
                bool M(List<Key> keys, Key a, Key b)
                {
                    return a.Equals(b) || keys.Contains(a) || object.Equals(a, b);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenStructIsRecordStruct()
    {
        return AnalyzerTestRunner.VerifyAsync<StructEqualityWithoutEquatableAnalyzer>("""
            record struct Key(int Value);

            class C
            {
                bool M(Key a, Key b)
                {
                    return a.Equals(b);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenStructHasTypedEqualsWithoutInterface()
    {
        return AnalyzerTestRunner.VerifyAsync<StructEqualityWithoutEquatableAnalyzer>("""
            struct Key
            {
                public int Value;

                public bool Equals(Key other) => Value == other.Value;
            }

            class C
            {
                bool M(Key a, Key b)
                {
                    return a.Equals(b);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenClassImplementsEquatableAndIsCompared()
    {
        return AnalyzerTestRunner.VerifyAsync<StructEqualityWithoutEquatableAnalyzer>("""
            using System;

            class Key : IEquatable<Key>
            {
                public bool Equals(Key? other) => true;
            }

            class C
            {
                bool M(Key a, Key b)
                {
                    return a.Equals(b);
                }
            }
            """);
    }
}
