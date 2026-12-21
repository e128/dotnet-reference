using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RecordMutableCollectionEqualityAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task PositionalRecordClass_ListParameter_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordMutableCollectionEqualityAnalyzer>("""
                           using System.Collections.Generic;

                           record Person({|E128177:List<string> Names|});
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RecordThatDeclaresGetHashCode_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordMutableCollectionEqualityAnalyzer>("""
                           using System.Collections.Generic;
                           using System.Linq;

                           record Person(List<string> Names)
                           {
                               public virtual bool Equals(Person? other) => other is not null && Names.SequenceEqual(other.Names);

                               public override int GetHashCode() => Names.Count;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task DerivedRecord_InheritsBaseGetHashCode_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordMutableCollectionEqualityAnalyzer>("""
                           using System.Collections.Generic;

                           record Base
                           {
                               public override int GetHashCode() => 0;
                           }

                           record Derived : Base
                           {
                               public List<string> Names { get; init; } = new();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NominalRecordClass_DictionaryProperty_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordMutableCollectionEqualityAnalyzer>("""
                           using System.Collections.Generic;

                           record Order
                           {
                               {|E128177:public Dictionary<string, int> Lines { get; init; } = new();|}
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RecordStruct_ArrayParameter_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordMutableCollectionEqualityAnalyzer>("""
                           record struct Point({|E128177:int[] Coordinates|});
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NominalRecordClass_MutableField_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordMutableCollectionEqualityAnalyzer>("""
                           using System.Collections.Generic;

                           record Inventory
                           {
                               private List<int> {|E128177:Items = new()|};
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PositionalRecord_IListParameter_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordMutableCollectionEqualityAnalyzer>("""
                           using System.Collections.Generic;

                           record Group({|E128177:IList<int> Items|});
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NominalRecordClass_HashSetProperty_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordMutableCollectionEqualityAnalyzer>("""
                           using System.Collections.Generic;

                           record Tags
                           {
                               {|E128177:public HashSet<string> Values { get; init; } = new();|}
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ImmutableCollectionAndStringMembers_DoNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordMutableCollectionEqualityAnalyzer>("""
                           using System.Collections.Frozen;
                           using System.Collections.Generic;
                           using System.Collections.Immutable;
                           using System.Collections.ObjectModel;

                           record Snapshot
                           {
                               public ImmutableArray<int> Numbers { get; init; }
                               public ImmutableList<string> Names { get; init; } = ImmutableList<string>.Empty;
                               public ImmutableDictionary<string, int> Map { get; init; } = ImmutableDictionary<string, int>.Empty;
                               public ReadOnlyCollection<int> ReadOnly { get; init; } = new(new List<int>());
                               public IReadOnlyList<int> View { get; init; } = new List<int>();
                               public FrozenSet<int> FrozenValues { get; init; } = FrozenSet.Create(1);
                               public FrozenDictionary<string, int> FrozenMap { get; init; } = FrozenDictionary.Create<string, int>();
                               public string Label { get; init; } = "";
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NonRecordClass_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordMutableCollectionEqualityAnalyzer>("""
                           using System.Collections.Generic;

                           class Holder
                           {
                               public List<int> Items { get; } = new();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ExpressionBodiedProperty_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordMutableCollectionEqualityAnalyzer>("""
                           using System.Collections.Generic;

                           record Cache
                           {
                               public List<int> Items => new();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StaticMember_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordMutableCollectionEqualityAnalyzer>("""
                           using System.Collections.Generic;

                           record Registry
                           {
                               public static List<int> Shared { get; } = new();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheBaseRecordOnlyHasTheGeneratedGetHashCode()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordMutableCollectionEqualityAnalyzer>("""
            using System.Collections.Generic;

            record Base(int Id);

            record Derived(int Id, {|E128177:List<int> Items|}) : Base(Id);
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheBaseRecordOnlyDeclaresAGetHashCodeOverload()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordMutableCollectionEqualityAnalyzer>("""
            using System.Collections.Generic;

            record Base(int Id)
            {
                public int GetHashCode(int salt) => Id + salt;
            }

            record Derived(int Id, {|E128177:List<int> Items|}) : Base(Id);
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForMembersOfATypeParameterType()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordMutableCollectionEqualityAnalyzer>("""
            record Box<T>(T Item)
            {
                public T Other { get; init; } = Item;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenThePropertyDeclaresNoAccessors()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordMutableCollectionEqualityAnalyzer>(
            """
            using System.Collections.Generic;

            record Widget
            {
                public List<int> Items { }
            }
            """,
            options: new AnalyzerTestOptions { CompilerDiagnostics = CompilerDiagnostics.None });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForStaticAndConstantFields()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordMutableCollectionEqualityAnalyzer>("""
            using System.Collections.Generic;

            record Widget
            {
                public static List<int> Shared = new();
                public const List<int>? Missing = null;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForAnInstanceFieldNextToAStaticField()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordMutableCollectionEqualityAnalyzer>("""
            using System.Collections.Generic;

            record Widget
            {
                public static List<int> Shared = new();
                public List<int> {|E128177:Items = new()|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForPropertiesThatNeverJoinEquality()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordMutableCollectionEqualityAnalyzer>("""
            using System.Collections.Generic;

            abstract record Widget
            {
                public static List<int> Shared { get; set; } = new();
                public abstract List<int> Declared { get; init; }
                public List<int> Computed => new();
                public List<int> WithBody { get { return new(); } }
                public List<int> WithSetterBody { get; set { _ = value; } }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForAnArrayInARecordStruct()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordMutableCollectionEqualityAnalyzer>("""
            record struct Pair({|E128177:int[] Values|});
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForADerivedRecordWhenTheBaseHasOnlyTheGeneratedHashCode()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordMutableCollectionEqualityAnalyzer>("""
            using System.Collections.Generic;

            record Base(int Id);

            record Derived(int Id) : Base(Id)
            {
                {|E128177:public HashSet<int> Tags { get; init; } = new();|}
            }
            """);
    }
}
