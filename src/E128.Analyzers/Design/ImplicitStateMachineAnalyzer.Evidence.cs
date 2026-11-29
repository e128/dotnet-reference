using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Design;

public sealed partial class ImplicitStateMachineAnalyzer
{
    private static IOperation? GetCondition(IOperation operation)
    {
        return operation switch
        {
            IConditionalOperation conditional => conditional.Condition,
            IWhileLoopOperation whileLoop => whileLoop.Condition,
            IForLoopOperation forLoop => forLoop.Condition,
            _ => null
        };
    }

    private static Dictionary<ISymbol, WriteStats> CollectTransitionWrites(
        (ISymbol Member, bool? Value, ISymbol Body, Location Location, bool IsInternal)[] writes,
        out Dictionary<ISymbol, Dictionary<ISymbol, WriteStats>> bodyWrites,
        out Dictionary<ISymbol, Location> bodyLocations)
    {
        var transitionWrites = new Dictionary<ISymbol, WriteStats>(SymbolEqualityComparer.Default);
        bodyWrites = new Dictionary<ISymbol, Dictionary<ISymbol, WriteStats>>(SymbolEqualityComparer.Default);
        bodyLocations = new Dictionary<ISymbol, Location>(SymbolEqualityComparer.Default);

        foreach (var (member, value, body, location, _) in writes)
        {
            if (IsLifecycleBody(body) || IsAccessorBody(body))
            {
                continue;
            }

            UpdateWriteStats(transitionWrites, member, value);
            AddBodyWrite(bodyWrites, bodyLocations, body, member, value, location);
        }

        return transitionWrites;
    }

    private static void UpdateWriteStats(
        Dictionary<ISymbol, WriteStats> writes,
        ISymbol member,
        bool? value)
    {
        if (!writes.TryGetValue(member, out var stats))
        {
            stats = new WriteStats();
            writes.Add(member, stats);
        }

        stats.Add(value);
    }

    private static void AddBodyWrite(
        Dictionary<ISymbol, Dictionary<ISymbol, WriteStats>> bodyWrites,
        Dictionary<ISymbol, Location> bodyLocations,
        ISymbol body,
        ISymbol member,
        bool? value,
        Location location)
    {
        if (!bodyWrites.TryGetValue(body, out var members))
        {
            members = new Dictionary<ISymbol, WriteStats>(SymbolEqualityComparer.Default);
            bodyWrites.Add(body, members);
            bodyLocations.Add(body, location);
        }

        UpdateWriteStats(members, member, value);
    }

    private static List<ISymbol> BuildCluster(
        ImmutableArray<ISymbol> candidates,
        Dictionary<ISymbol, WriteStats> transitionWrites)
    {
        var cluster = new List<ISymbol>();
        foreach (var candidate in candidates)
        {
            if (transitionWrites.TryGetValue(candidate, out var stats) && stats.IsTwoValued)
            {
                cluster.Add(candidate);
            }
        }

        return cluster;
    }

    private static Location? FindCoWrite(
        Dictionary<ISymbol, Dictionary<ISymbol, WriteStats>> bodyWrites,
        Dictionary<ISymbol, Location> bodyLocations,
        HashSet<ISymbol> cluster)
    {
        return FindWriteByBody(bodyWrites, bodyLocations, cluster, HasMixedTransition);
    }

    private static Location? FindContrastingCoWrite(
        Dictionary<ISymbol, Dictionary<ISymbol, WriteStats>> bodyWrites,
        Dictionary<ISymbol, Location> bodyLocations,
        HashSet<ISymbol> cluster)
    {
        return FindWriteByBody(bodyWrites, bodyLocations, cluster, HasContrastingCoWrite);
    }

    private static Location? FindWriteByBody(
        Dictionary<ISymbol, Dictionary<ISymbol, WriteStats>> bodyWrites,
        Dictionary<ISymbol, Location> bodyLocations,
        HashSet<ISymbol> cluster,
        System.Func<Dictionary<ISymbol, WriteStats>, HashSet<ISymbol>, bool> predicate)
    {
        Location? earliest = null;
        foreach (var pair in bodyWrites)
        {
            if (!predicate(pair.Value, cluster)
                || !bodyLocations.TryGetValue(pair.Key, out var location))
            {
                continue;
            }

            if (earliest is null || location.SourceSpan.Start < earliest.SourceSpan.Start)
            {
                earliest = location;
            }
        }

        return earliest;
    }

    private static bool HasMixedTransition(
        Dictionary<ISymbol, WriteStats> writes,
        HashSet<ISymbol> cluster)
    {
        var count = 0;
        var sawTrue = false;
        var sawFalse = false;
        var sawUnknown = false;

        foreach (var pair in writes)
        {
            if (!cluster.Contains(pair.Key))
            {
                continue;
            }

            count++;
            sawTrue |= pair.Value.SawTrue;
            sawFalse |= pair.Value.SawFalse;
            sawUnknown |= pair.Value.SawUnknown;
        }

        return count >= MinClusterMembersPerSite && (sawUnknown || (sawTrue && sawFalse));
    }

    private static bool HasContrastingCoWrite(
        Dictionary<ISymbol, WriteStats> writes,
        HashSet<ISymbol> cluster)
    {
        var count = 0;
        var sawTrue = false;
        var sawFalse = false;

        foreach (var pair in writes)
        {
            if (!cluster.Contains(pair.Key))
            {
                continue;
            }

            count++;
            sawTrue |= pair.Value.SawTrue;
            sawFalse |= pair.Value.SawFalse;
        }

        return count >= MinClusterMembersPerSite && sawTrue && sawFalse;
    }

    private static Location? FindCoRead(
        ReadEvidence[] reads,
        HashSet<ISymbol> cluster)
    {
        Location? earliest = null;
        foreach (var read in reads)
        {
            if (CountClusterMembers(read.Members, cluster) < MinClusterMembersPerSite
                || !ContainsClusterMember(read.Negated, cluster))
            {
                continue;
            }

            if (earliest is null || read.Location.SourceSpan.Start < earliest.SourceSpan.Start)
            {
                earliest = read.Location;
            }
        }

        return earliest;
    }

    private static bool ContainsClusterMember(IEnumerable<ISymbol> members, HashSet<ISymbol> cluster)
    {
        foreach (var member in members)
        {
            if (cluster.Contains(member))
            {
                return true;
            }
        }

        return false;
    }

    private static int CountClusterMembers(IEnumerable<ISymbol> members, HashSet<ISymbol> cluster)
    {
        var count = 0;
        foreach (var member in members)
        {
            if (cluster.Contains(member))
            {
                count++;
            }
        }

        return count;
    }

    private static int CountTransitionBodies(
        Dictionary<ISymbol, Dictionary<ISymbol, WriteStats>> bodyWrites,
        HashSet<ISymbol> cluster)
    {
        var count = 0;
        foreach (var pair in bodyWrites)
        {
            foreach (var member in pair.Value.Keys)
            {
                if (cluster.Contains(member))
                {
                    count++;
                    break;
                }
            }
        }

        return count;
    }

    private static HashSet<ISymbol> GetWriteBodies(
        ISymbol member,
        Dictionary<ISymbol, Dictionary<ISymbol, WriteStats>> bodyWrites)
    {
        var bodies = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        foreach (var pair in bodyWrites)
        {
            if (pair.Value.ContainsKey(member))
            {
                _ = bodies.Add(pair.Key);
            }
        }

        return bodies;
    }

    private static Location? FindEarliestWrite(
        Dictionary<ISymbol, Location> bodyLocations,
        HashSet<ISymbol> first,
        HashSet<ISymbol> second)
    {
        Location? earliest = null;
        foreach (var body in first)
        {
            earliest = FindEarliestLocation(bodyLocations, body, earliest);
        }

        foreach (var body in second)
        {
            earliest = FindEarliestLocation(bodyLocations, body, earliest);
        }

        return earliest;
    }

    private static Location? FindEarliestLocation(
        Dictionary<ISymbol, Location> bodyLocations,
        ISymbol body,
        Location? earliest)
    {
        if (!bodyLocations.TryGetValue(body, out var location))
        {
            return earliest;
        }

        return earliest is null || location.SourceSpan.Start < earliest.SourceSpan.Start ? location : earliest;
    }

    private static Dictionary<ISymbol, bool> CollectNullableTransitions(NullableWrite[] writes)
    {
        var sawNull = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        var sawValue = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        var transition = new Dictionary<ISymbol, bool>(SymbolEqualityComparer.Default);

        foreach (var write in writes)
        {
            if (IsLifecycleBody(write.Body) || IsAccessorBody(write.Body))
            {
                continue;
            }

            _ = write.IsNull ? sawNull.Add(write.Member) : sawValue.Add(write.Member);
            if (sawNull.Contains(write.Member) && sawValue.Contains(write.Member))
            {
                transition[write.Member] = true;
            }
        }

        return transition;
    }

    private static bool IsNegated(IOperation reference, IOperation condition)
    {
        for (var current = reference.Parent; current is not null; current = current.Parent)
        {
            if (current is IUnaryOperation { OperatorKind: UnaryOperatorKind.Not })
            {
                return true;
            }

            if (current is IBinaryOperation binary && IsNegatingComparison(binary))
            {
                return true;
            }

            if (current is IIsPatternOperation pattern && IsNegatingPattern(pattern))
            {
                return true;
            }

            if (current == condition)
            {
                break;
            }
        }

        return false;
    }

    private static bool IsNegatingComparison(IBinaryOperation binary)
    {
        return binary.OperatorKind is BinaryOperatorKind.NotEquals
            ? IsBooleanConstant(binary.RightOperand, true)
              || IsBooleanConstant(binary.LeftOperand, true)
            : binary.OperatorKind is BinaryOperatorKind.Equals
              && (IsBooleanConstant(binary.RightOperand, false)
                  || IsBooleanConstant(binary.LeftOperand, false));
    }

    private static bool IsNegatingPattern(IIsPatternOperation pattern)
    {
        return pattern.Pattern is IConstantPatternOperation constant
            ? IsBooleanConstant(constant.Value, false)
            : pattern.Pattern is INegatedPatternOperation { Pattern: IConstantPatternOperation inner }
              && IsBooleanConstant(inner.Value, true);
    }

    private static bool IsBooleanConstant(IOperation operation, bool expected)
    {
        return operation.ConstantValue is { HasValue: true, Value: bool value } && value == expected;
    }
}
