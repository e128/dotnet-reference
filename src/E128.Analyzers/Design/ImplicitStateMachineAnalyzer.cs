using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Design;

/// <summary>
///     E128218: Flags a type that encodes one state with several members.
///     The rule reports a cluster of mutable bools, a lifecycle pair of
///     separate-site flags, a nullable union, or a nullable member beside a
///     lifecycle flag.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed partial class ImplicitStateMachineAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128218";
    internal const string OptionKey = "e128_min_state_flags";
    internal const string MinTransitionBodiesOptionKey = "e128_state_min_transition_bodies";
    private const int DefaultMinFlags = 2;
    private const int DefaultMinTransitionBodies = 1;
    private const int MinClusterMembersPerSite = 2;
    private const int MinWriteArguments = 2;

    private static readonly string[] LifecycleStems =
    [
        "activ", "arm", "attach", "busy", "cancel", "close", "complet", "connect", "detach",
        "dispos", "fail", "fault", "finish", "generat", "idle", "initiali", "load", "open",
        "pause", "publish", "ready", "refresh", "resume", "run", "start", "stop", "subscrib",
        "synth", "watch"
    ];

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "State encoded across several members",
        "'{0}' encodes one state with {1} members: {2}. Use one explicit state type and one transition method.",
        "E128-Design",
        DiagnosticSeverity.Info,
        true,
        "Several mutable members change together, so they encode one state with scattered transitions. " +
        "Replace them with one explicit state type and one transition method. Set e128_min_state_flags to change the minimum member count. " +
        "Set e128_state_min_transition_bodies to require more than one transition body.",
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(OnCompilationStart);
    }

    private static void OnCompilationStart(CompilationStartAnalysisContext context)
    {
        var obsoleteAttribute = context.Compilation.GetTypeByMetadataName("System.ObsoleteAttribute");
        var interlockedType = context.Compilation.GetTypeByMetadataName("System.Threading.Interlocked");
        var volatileType = context.Compilation.GetTypeByMetadataName("System.Threading.Volatile");
        var unsafeType = context.Compilation.GetTypeByMetadataName("System.Runtime.CompilerServices.Unsafe");
        var evidenceMap = new ConcurrentDictionary<ISymbol, TypeEvidence>(SymbolEqualityComparer.Default);
        var aliases = new ConcurrentDictionary<ILocalSymbol, RefAlias>(SymbolEqualityComparer.Default);
        var deferredWrites = new ConcurrentQueue<DeferredWrite>();

        context.RegisterOperationAction(
            ctx => RecordWrite(ctx, evidenceMap, obsoleteAttribute, unsafeType, aliases, deferredWrites),
            OperationKind.SimpleAssignment,
            OperationKind.CompoundAssignment);

        context.RegisterOperationAction(
            ctx => RecordRefAlias(ctx, evidenceMap, obsoleteAttribute, aliases),
            OperationKind.VariableDeclarator);

        context.RegisterOperationAction(
            ctx => RecordConditionRead(ctx, evidenceMap, obsoleteAttribute),
            OperationKind.Conditional,
            OperationKind.Loop);

        context.RegisterOperationAction(
            ctx => RecordInvocation(ctx, evidenceMap, obsoleteAttribute, interlockedType, volatileType),
            OperationKind.Invocation);

        context.RegisterCompilationEndAction(ctx => Report(ctx, evidenceMap, aliases, deferredWrites));
    }

    private static void Report(
        CompilationAnalysisContext context,
        ConcurrentDictionary<ISymbol, TypeEvidence> evidenceMap,
        ConcurrentDictionary<ILocalSymbol, RefAlias> aliases,
        ConcurrentQueue<DeferredWrite> deferredWrites)
    {
        ResolveDeferredWrites(aliases, deferredWrites);
        foreach (var pair in evidenceMap)
        {
            TryReportType(context, pair.Value, aliases);
        }
    }

    private static void TryReportType(
        CompilationAnalysisContext context,
        TypeEvidence evidence,
        ConcurrentDictionary<ILocalSymbol, RefAlias> aliases)
    {
        var type = evidence.Type;
        if (!evidence.HasStateCandidates || type.Locations.Length is 0)
        {
            return;
        }

        var tree = type.Locations[0].SourceTree;
        if (tree is null)
        {
            return;
        }

        var options = context.Options.AnalyzerConfigOptionsProvider.GetOptions(tree);
        var reads = ResolveReads(evidence, aliases);
        if (!TryFindFinding(evidence, reads, options, out var finding) || finding is null)
        {
            return;
        }

        ReportType(context, type, finding);
    }

    private static bool TryFindFinding(
        TypeEvidence evidence,
        ReadEvidence[] reads,
        AnalyzerConfigOptions options,
        out StateFinding? finding)
    {
        var isBoolType = IsBooleanClusterType(evidence.Type);
        if (isBoolType && TryFindBooleanCluster(evidence, reads, options, out finding))
        {
            return true;
        }

        if (ReadMinFlags(options) > MinClusterMembersPerSite)
        {
            finding = null;
            return false;
        }

        if ((isBoolType && TryFindLifecyclePair(evidence, reads, out finding))
            || TryFindNullableUnion(evidence, out finding)
            || TryFindNullableBoolPair(evidence, reads, out finding))
        {
            return true;
        }

        finding = null;
        return false;
    }

    private static bool TryFindBooleanCluster(
        TypeEvidence evidence,
        ReadEvidence[] reads,
        AnalyzerConfigOptions options,
        out StateFinding? finding)
    {
        finding = null;
        if (!evidence.HasCandidates || !evidence.HasInternalWrite)
        {
            return false;
        }

        var minFlags = ReadMinFlags(options);
        var transitionWrites = CollectTransitionWrites(
            evidence.GetWrites(),
            out var bodyWrites,
            out var bodyLocations);
        var cluster = BuildCluster(evidence.GetCandidates(), transitionWrites);

        if (cluster.Count < minFlags)
        {
            return false;
        }

        var clusterSet = new HashSet<ISymbol>(cluster, SymbolEqualityComparer.Default);
        if (cluster.Count is MinClusterMembersPerSite)
        {
            return TryFindPairCluster(cluster, bodyWrites, bodyLocations, clusterSet, options, out finding);
        }

        if (CountTransitionBodies(bodyWrites, clusterSet) < ReadMinTransitionBodies(options))
        {
            return false;
        }

        var coWrite = FindCoWrite(bodyWrites, bodyLocations, clusterSet);
        var coRead = coWrite is null && cluster.Count >= minFlags + 1
            ? FindCoRead(reads, clusterSet)
            : null;

        if (coWrite is null && coRead is null)
        {
            return false;
        }

        finding = CreateFinding(cluster, coWrite, coRead);
        return true;
    }

    private static bool TryFindPairCluster(
        List<ISymbol> cluster,
        Dictionary<ISymbol, Dictionary<ISymbol, WriteStats>> bodyWrites,
        Dictionary<ISymbol, Location> bodyLocations,
        HashSet<ISymbol> clusterSet,
        AnalyzerConfigOptions options,
        out StateFinding? finding)
    {
        finding = null;
        if (CountTransitionBodies(bodyWrites, clusterSet) < Math.Max(MinClusterMembersPerSite, ReadMinTransitionBodies(options)))
        {
            return false;
        }

        var contrasting = FindContrastingCoWrite(bodyWrites, bodyLocations, clusterSet);
        if (contrasting is null)
        {
            return false;
        }

        finding = CreateFinding(cluster, contrasting, null);
        return true;
    }

    private static bool TryFindLifecyclePair(
        TypeEvidence evidence,
        ReadEvidence[] reads,
        out StateFinding? finding)
    {
        finding = null;
        if (!evidence.HasInternalWrite)
        {
            return false;
        }

        var transitionWrites = CollectTransitionWrites(
            evidence.GetWrites(),
            out var bodyWrites,
            out var bodyLocations);
        var readMembers = CollectReadMembers(reads);
        var flags = new List<ISymbol>();
        var writeBodies = new Dictionary<ISymbol, HashSet<ISymbol>>(SymbolEqualityComparer.Default);

        foreach (var candidate in evidence.GetCandidates().OrderBy(static member => member.Name, StringComparer.Ordinal))
        {
            if (IsLifecycleFlag(candidate, transitionWrites, readMembers))
            {
                flags.Add(candidate);
                writeBodies.Add(candidate, GetWriteBodies(candidate, bodyWrites));
            }
        }

        return TryFindDisjointPair(flags, writeBodies, bodyLocations, out finding);
    }

    private static bool IsLifecycleFlag(
        ISymbol candidate,
        Dictionary<ISymbol, WriteStats> transitionWrites,
        HashSet<ISymbol> readMembers)
    {
        return transitionWrites.TryGetValue(candidate, out var stats)
               && stats.OnlyTrue
               && readMembers.Contains(candidate)
               && IsLifecycleName(candidate.Name);
    }

    private static bool TryFindDisjointPair(
        List<ISymbol> flags,
        Dictionary<ISymbol, HashSet<ISymbol>> writeBodies,
        Dictionary<ISymbol, Location> bodyLocations,
        out StateFinding? finding)
    {
        finding = null;
        for (var first = 0; first < flags.Count; first++)
        {
            for (var second = first + 1; second < flags.Count; second++)
            {
                if (writeBodies[flags[first]].Overlaps(writeBodies[flags[second]]))
                {
                    continue;
                }

                finding = new StateFinding(
                    "lifecycle-pair",
                    [.. SortNames(flags[first], flags[second])],
                    MinClusterMembersPerSite,
                    FindEarliestWrite(bodyLocations, writeBodies[flags[first]], writeBodies[flags[second]]),
                    null);
                return true;
            }
        }

        return false;
    }

    private static bool TryFindNullableUnion(TypeEvidence evidence, out StateFinding? finding)
    {
        finding = null;
        var unionReads = evidence.GetUnionReads();
        if (unionReads.Length is 0)
        {
            return false;
        }

        var earliest = unionReads
            .OrderBy(static read => read.Location.SourceSpan.Start)
            .First();

        finding = new StateFinding(
            "nullable-union",
            [.. SortNames(earliest.Nullable, earliest.Bool)],
            MinClusterMembersPerSite,
            earliest.Location,
            null);
        return true;
    }

    private static bool TryFindNullableBoolPair(
        TypeEvidence evidence,
        ReadEvidence[] reads,
        out StateFinding? finding)
    {
        finding = null;
        if (!evidence.HasNullableCandidates)
        {
            return false;
        }

        var transitionWrites = CollectTransitionWrites(evidence.GetWrites(), out _, out _);
        var nullableTransitions = CollectNullableTransitions(evidence.GetNullableWrites());

        foreach (var read in reads.OrderBy(static item => item.Location.SourceSpan.Start))
        {
            if (TryFindPairInRead(read, nullableTransitions, transitionWrites, out finding))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryFindPairInRead(
        ReadEvidence read,
        Dictionary<ISymbol, bool> nullableTransitions,
        Dictionary<ISymbol, WriteStats> transitionWrites,
        out StateFinding? finding)
    {
        finding = null;
        if (read.Nullable.Length is 0 || read.Members.Length is 0)
        {
            return false;
        }

        foreach (var nullable in read.Nullable)
        {
            if (!nullableTransitions.ContainsKey(nullable))
            {
                continue;
            }

            foreach (var boolMember in read.Members)
            {
                if (IsNullableBoolPair(nullable, boolMember, transitionWrites))
                {
                    finding = new StateFinding(
                        "nullable-bool-pair",
                        [.. SortNames(nullable, boolMember)],
                        MinClusterMembersPerSite,
                        read.Location,
                        null);
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsNullableBoolPair(
        ISymbol nullable,
        ISymbol boolMember,
        Dictionary<ISymbol, WriteStats> transitionWrites)
    {
        return transitionWrites.ContainsKey(boolMember)
               && (IsLifecycleName(nullable.Name) || IsLifecycleName(boolMember.Name));
    }

    private static HashSet<ISymbol> CollectReadMembers(ReadEvidence[] reads)
    {
        var members = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        foreach (var read in reads)
        {
            foreach (var member in read.Members)
            {
                _ = members.Add(member);
            }
        }

        return members;
    }

    private static StateFinding CreateFinding(List<ISymbol> cluster, Location? coWrite, Location? coRead)
    {
        return new StateFinding(
            BoolClusterKind,
            [.. cluster.Select(static member => member.Name).OrderBy(static name => name, StringComparer.Ordinal)],
            cluster.Count,
            coWrite,
            coRead);
    }

    private static IEnumerable<string> SortNames(ISymbol first, ISymbol second)
    {
        return new[] { first.Name, second.Name }.OrderBy(static name => name, StringComparer.Ordinal);
    }

    private static void ReportType(
        CompilationAnalysisContext context,
        INamedTypeSymbol type,
        StateFinding finding)
    {
        var additional = new List<Location>(2);
        if (finding.FirstLocation is not null)
        {
            additional.Add(finding.FirstLocation);
        }

        if (finding.SecondLocation is not null)
        {
            additional.Add(finding.SecondLocation);
        }

        var properties = ImmutableDictionary<string, string?>.Empty
            .Add(KindKey, finding.Kind)
            .Add(MembersKey, string.Join(",", finding.Names));

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            type.Locations[0],
            additional,
            properties,
            type.Name,
            finding.Count,
            string.Join(", ", finding.Names)));
    }
}
