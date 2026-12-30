using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class AlternateLookupComparerAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenACreatedCustomComparerLacksTheAlternateInterface()
    {
        return AnalyzerTestRunner.VerifyAsync<AlternateLookupComparerAnalyzer>("""
                           using System;
                           using System.Collections.Generic;

                           sealed class LengthComparer : IEqualityComparer<string>
                           {
                               public bool Equals(string x, string y) => x.Length == y.Length;

                               public int GetHashCode(string obj) => obj.Length;
                           }

                           class C
                           {
                               private readonly Dictionary<string, int> _cache = new(new LengthComparer());

                               int Lookup(ReadOnlySpan<char> key)
                               {
                                   var lookup = {|E128476:_cache.GetAlternateLookup<ReadOnlySpan<char>>()|};
                                   return lookup[key];
                               }
                           }
                           """, options: new AnalyzerTestOptions { MessageArguments = [["ReadOnlySpan<char>", "Dictionary", "string"]] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheDefaultComparerHasANonStringKey()
    {
        return AnalyzerTestRunner.VerifyAsync<AlternateLookupComparerAnalyzer>("""
                           using System.Collections.Generic;

                           class C
                           {
                               bool Has(long key)
                               {
                                   var set = new HashSet<int>();
                                   return {|E128476:set.GetAlternateLookup<long>()|}.Contains(key);
                               }
                           }
                           """, options: new AnalyzerTestOptions { MessageArguments = [["long", "HashSet", "int"]] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAStringKeyUsesAnAlternateTypeOtherThanACharSpan()
    {
        return AnalyzerTestRunner.VerifyAsync<AlternateLookupComparerAnalyzer>("""
                           using System;
                           using System.Collections.Concurrent;
                           using System.Collections.Generic;

                           class C
                           {
                               void Build()
                               {
                                   var plain = new ConcurrentDictionary<string, int>();
                                   var ordinal = new Dictionary<string, int>(StringComparer.Ordinal);

                                   _ = {|E128476:plain.GetAlternateLookup<int>()|};
                                   _ = {|E128476:ordinal.GetAlternateLookup<ReadOnlySpan<byte>>()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheDefaultComparerDependsOnTheKeyTypeParameter()
    {
        return AnalyzerTestRunner.VerifyAsync<AlternateLookupComparerAnalyzer>("""
            using System;
            using System.Collections.Generic;
            class Cache<TKey> where TKey : notnull
            {
                private readonly Dictionary<TKey, int> _items = new();
                public bool Has(ReadOnlySpan<char> key) => _items.GetAlternateLookup<ReadOnlySpan<char>>().ContainsKey(key);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenABuiltInStringComparerUsesACharSpan()
    {
        return AnalyzerTestRunner.VerifyAsync<AlternateLookupComparerAnalyzer>("""
                           using System;
                           using System.Collections.Concurrent;
                           using System.Collections.Generic;

                           class C
                           {
                               void Build()
                               {
                                   var plain = new Dictionary<string, int>();
                                   var ordinal = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                                   var culture = new Dictionary<string, int>(StringComparer.InvariantCulture);
                                   var current = new ConcurrentDictionary<string, int>(StringComparer.CurrentCultureIgnoreCase);
                                   var explicitDefault = new HashSet<string>(EqualityComparer<string>.Default);

                                   _ = plain.GetAlternateLookup<ReadOnlySpan<char>>();
                                   _ = ordinal.GetAlternateLookup<ReadOnlySpan<char>>();
                                   _ = culture.GetAlternateLookup<ReadOnlySpan<char>>();
                                   _ = current.GetAlternateLookup<ReadOnlySpan<char>>();
                                   _ = explicitDefault.GetAlternateLookup<ReadOnlySpan<char>>();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenACreatedComparerImplementsTheAlternateInterface()
    {
        return AnalyzerTestRunner.VerifyAsync<AlternateLookupComparerAnalyzer>("""
                           using System;
                           using System.Collections.Generic;

                           class SpanComparer : IEqualityComparer<string>, IAlternateEqualityComparer<ReadOnlySpan<char>, string>
                           {
                               public bool Equals(string x, string y) => string.Equals(x, y, StringComparison.Ordinal);

                               public int GetHashCode(string obj) => obj.Length;

                               public bool Equals(ReadOnlySpan<char> alternate, string other) => alternate.SequenceEqual(other.AsSpan());

                               public int GetHashCode(ReadOnlySpan<char> alternate) => alternate.Length;

                               public string Create(ReadOnlySpan<char> alternate) => alternate.ToString();
                           }

                           sealed class DerivedSpanComparer : SpanComparer
                           {
                           }

                           class C
                           {
                               void Build()
                               {
                                   var direct = new Dictionary<string, int>(new SpanComparer());
                                   var derived = new HashSet<string>(new DerivedSpanComparer());

                                   _ = direct.GetAlternateLookup<ReadOnlySpan<char>>();
                                   _ = derived.GetAlternateLookup<ReadOnlySpan<char>>();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheComparerOrCollectionIsUnknown()
    {
        return AnalyzerTestRunner.VerifyAsync<AlternateLookupComparerAnalyzer>("""
                           using System;
                           using System.Collections.Generic;

                           sealed class LengthComparer : IEqualityComparer<string>
                           {
                               public bool Equals(string x, string y) => x.Length == y.Length;

                               public int GetHashCode(string obj) => obj.Length;
                           }

                           sealed class NamedMap : Dictionary<int, int>
                           {
                           }

                           class C
                           {
                               private static readonly IEqualityComparer<string> Shared = new LengthComparer();

                               void Build(Dictionary<int, int> parameter, IEqualityComparer<string> comparer)
                               {
                                   var fromField = new Dictionary<string, int>(Shared);
                                   var fromParameter = new HashSet<string>(comparer);
                                   var derived = new NamedMap();

                                   _ = parameter.GetAlternateLookup<long>();
                                   _ = fromField.GetAlternateLookup<ReadOnlySpan<char>>();
                                   _ = fromParameter.GetAlternateLookup<ReadOnlySpan<char>>();
                                   _ = derived.GetAlternateLookup<long>();
                                   _ = parameter.TryGetAlternateLookup<long>(out _);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAUserTypeDeclaresAGetAlternateLookupMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<AlternateLookupComparerAnalyzer>("""
                           sealed class Cache
                           {
                               public int GetAlternateLookup<T>() => 0;
                           }

                           class C
                           {
                               int Build() => new Cache().GetAlternateLookup<long>();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAlternateComparersAreUnavailable()
    {
        return AnalyzerTestRunner.VerifyAsync<AlternateLookupComparerAnalyzer>("""
                           using System.Collections.Generic;

                           class C
                           {
                               HashSet<int> Build() => new HashSet<int>();
                           }
                           """, options: new AnalyzerTestOptions { References = ReferenceAssemblies.NetStandard.NetStandard20 });
    }
}
