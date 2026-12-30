using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class FrozenConversionComparerAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenALocalDictionaryWithACaseInsensitiveComparerIsFrozen()
    {
        return AnalyzerTestRunner.VerifyAsync<FrozenConversionComparerAnalyzer>("""
                           using System;
                           using System.Collections.Frozen;
                           using System.Collections.Generic;

                           class C
                           {
                               FrozenDictionary<string, int> Build()
                               {
                                   var source = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["a"] = 1 };
                                   return {|E128475:source.ToFrozenDictionary()|};
                               }
                           }
                           """, options: new AnalyzerTestOptions { MessageArguments = [["ToFrozenDictionary", "Dictionary"]] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAReadonlyHashSetFieldWithACustomComparerIsFrozenThroughTheStaticForm()
    {
        return AnalyzerTestRunner.VerifyAsync<FrozenConversionComparerAnalyzer>("""
                           using System.Collections.Frozen;
                           using System.Collections.Generic;

                           sealed class LengthComparer : IEqualityComparer<string>
                           {
                               public bool Equals(string x, string y) => x.Length == y.Length;

                               public int GetHashCode(string obj) => obj.Length;
                           }

                           class C
                           {
                               private readonly HashSet<string> _names = new(new LengthComparer());

                               FrozenSet<string> Freeze() => {|E128475:FrozenSet.ToFrozenSet(_names)|};
                           }
                           """, options: new AnalyzerTestOptions { MessageArguments = [["ToFrozenSet", "HashSet"]] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnInlineConcurrentDictionaryWithACultureComparerIsFrozen()
    {
        return AnalyzerTestRunner.VerifyAsync<FrozenConversionComparerAnalyzer>("""
                           using System;
                           using System.Collections.Concurrent;
                           using System.Collections.Frozen;

                           class C
                           {
                               FrozenDictionary<string, int> Build() =>
                                   {|E128475:new ConcurrentDictionary<string, int>(StringComparer.InvariantCultureIgnoreCase).ToFrozenDictionary()|};
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheSourceCopiesItemsAndTakesAComparerFromAParameter()
    {
        return AnalyzerTestRunner.VerifyAsync<FrozenConversionComparerAnalyzer>("""
                           using System.Collections.Frozen;
                           using System.Collections.Generic;

                           class C
                           {
                               FrozenSet<string> Build(IEnumerable<string> items, IEqualityComparer<string> comparer)
                               {
                                   var set = new HashSet<string>(items, comparer);
                                   return {|E128475:set.ToFrozenSet()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSourceUsesTheDefaultOrAnEquivalentComparer()
    {
        return AnalyzerTestRunner.VerifyAsync<FrozenConversionComparerAnalyzer>("""
                           using System;
                           using System.Collections.Frozen;
                           using System.Collections.Generic;

                           class C
                           {
                               void Build()
                               {
                                   var plain = new Dictionary<string, int>();
                                   var sized = new HashSet<int>(16);
                                   var ordinal = new HashSet<string>(StringComparer.Ordinal);
                                   var defaultComparer = new HashSet<string>(EqualityComparer<string>.Default);
                                   var nullComparer = new HashSet<string>((IEqualityComparer<string>)null);
                                   var defaultLiteral = new Dictionary<string, int>(default(IEqualityComparer<string>));

                                   _ = plain.ToFrozenDictionary();
                                   _ = sized.ToFrozenSet();
                                   _ = ordinal.ToFrozenSet();
                                   _ = defaultComparer.ToFrozenSet();
                                   _ = nullComparer.ToFrozenSet();
                                   _ = defaultLiteral.ToFrozenDictionary();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheConversionPassesAComparerOrUsesASelector()
    {
        return AnalyzerTestRunner.VerifyAsync<FrozenConversionComparerAnalyzer>("""
                           using System;
                           using System.Collections.Frozen;
                           using System.Collections.Generic;

                           class C
                           {
                               void Build()
                               {
                                   var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                                   var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

                                   _ = set.ToFrozenSet(set.Comparer);
                                   _ = set.ToFrozenSet(null);
                                   _ = map.ToFrozenDictionary(map.Comparer);
                                   _ = map.ToFrozenDictionary(pair => pair.Key);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSourceComparerIsUnknown()
    {
        return AnalyzerTestRunner.VerifyAsync<FrozenConversionComparerAnalyzer>("""
                           using System;
                           using System.Collections.Frozen;
                           using System.Collections.Generic;

                           class C
                           {
                               private HashSet<string> _mutable = new(StringComparer.OrdinalIgnoreCase);

                               void Build(HashSet<string> parameter, bool flag)
                               {
                                   var reassigned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                                   if (flag)
                                   {
                                       reassigned = parameter;
                                   }

                                   _ = parameter.ToFrozenSet();
                                   _ = _mutable.ToFrozenSet();
                                   _ = reassigned.ToFrozenSet();
                                   _ = Create().ToFrozenSet();
                               }

                               static HashSet<string> Create() => new(StringComparer.OrdinalIgnoreCase);
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSourceIsNotAHashedCollection()
    {
        return AnalyzerTestRunner.VerifyAsync<FrozenConversionComparerAnalyzer>("""
                           using System;
                           using System.Collections.Frozen;
                           using System.Collections.Generic;

                           sealed class NamedSet : HashSet<string>
                           {
                               public NamedSet(IEqualityComparer<string> comparer)
                                   : base(comparer)
                               {
                               }
                           }

                           class C
                           {
                               void Build()
                               {
                                   var list = new List<string>();
                                   var sorted = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
                                   var derived = new NamedSet(StringComparer.OrdinalIgnoreCase);
                                   var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

                                   _ = list.ToFrozenSet();
                                   _ = sorted.ToFrozenSet();
                                   _ = derived.ToFrozenSet();
                                   _ = map.Keys.ToFrozenSet();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAUserExtensionSharesTheName()
    {
        return AnalyzerTestRunner.VerifyAsync<FrozenConversionComparerAnalyzer>("""
                           using System;
                           using System.Collections.Generic;

                           static class LocalFreeze
                           {
                               public static HashSet<T> ToFrozenSet<T>(this HashSet<T> source, IEqualityComparer<T> comparer = null) => source;

                               public static Dictionary<TKey, TValue> ToFrozenDictionary<TKey, TValue>(
                                   this Dictionary<TKey, TValue> source,
                                   IEqualityComparer<TKey> comparer = null) => source;
                           }

                           class C
                           {
                               void Build()
                               {
                                   var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                                   var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

                                   _ = set.ToFrozenSet();
                                   _ = map.ToFrozenDictionary();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheFrozenCollectionsAreUnavailable()
    {
        return AnalyzerTestRunner.VerifyAsync<FrozenConversionComparerAnalyzer>("""
                           using System;
                           using System.Collections.Generic;

                           class C
                           {
                               HashSet<string> Build() => new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                           }
                           """, options: new AnalyzerTestOptions { References = ReferenceAssemblies.NetStandard.NetStandard20 });
    }
}
