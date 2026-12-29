using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Style;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class WallClockElapsedAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128398";

    internal const string DateTimeOffsetTypeName = "System.DateTimeOffset";

    internal const string StopwatchTypeName = "System.Diagnostics.Stopwatch";

    internal const string TimeSpanTypeName = "System.TimeSpan";

    private const string UtcNowName = "UtcNow";
    private const string NowName = "Now";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Elapsed time measured by wall-clock subtraction",
        "Measure elapsed time with Stopwatch.GetTimestamp instead of subtracting wall-clock readings",
        "E128-Style",
        DiagnosticSeverity.Warning,
        true,
        "The wall clock can jump after a time-sync adjustment or a manual change, so the difference of two readings can be too long, too short or negative. Stopwatch.GetTimestamp and Stopwatch.GetElapsedTime read a monotonic counter and measure elapsed time. The rule reports a local that is initialized from Now or UtcNow on DateTime or DateTimeOffset, is assigned once, and has no use except as the right operand of a subtraction from the same property read in the same method. Any other use of the local, such as logging, storing, passing or returning it, means the timestamp itself is wanted, so the rule stays silent. The basis is advisory, not a standard. The fix replaces the local with a long that holds Stopwatch.GetTimestamp() and each subtraction with Stopwatch.GetElapsedTime(local), which needs the overload from .NET 7 and still returns a TimeSpan. It declines when the compilation lacks the overload.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            if (!SyntaxTokenScan.ContainsAny(start.Compilation, [NowName, UtcNowName], start.CancellationToken))
            {
                return;
            }

            var dateTimeOffsetType = start.Compilation.GetTypeByMetadataName(DateTimeOffsetTypeName);
            var timeSpanType = start.Compilation.GetTypeByMetadataName(TimeSpanTypeName);
            if (dateTimeOffsetType is null
                || timeSpanType is null
                || start.Compilation.GetTypeByMetadataName(StopwatchTypeName) is null)
            {
                return;
            }

            start.RegisterOperationBlockAction(blockContext => AnalyzeBlock(blockContext, dateTimeOffsetType, timeSpanType));
        });
    }

    private static void AnalyzeBlock(
        OperationBlockAnalysisContext context,
        INamedTypeSymbol dateTimeOffsetType,
        INamedTypeSymbol timeSpanType)
    {
        var candidates = CollectCandidates(context, dateTimeOffsetType);
        if (candidates.Count is 0)
        {
            return;
        }

        MarkUses(context, candidates, timeSpanType);
        ReportCandidates(context, candidates);
    }

    private static Dictionary<ILocalSymbol, Candidate> CollectCandidates(
        OperationBlockAnalysisContext context,
        INamedTypeSymbol dateTimeOffsetType)
    {
        var candidates = new Dictionary<ILocalSymbol, Candidate>(SymbolEqualityComparer.Default);
        foreach (var block in context.OperationBlocks)
        {
            foreach (var operation in block.DescendantsAndSelf())
            {
                if (operation is IVariableDeclaratorOperation { Initializer.Value: IPropertyReferenceOperation read } declarator
                    && IsWallClockRead(read, dateTimeOffsetType)
                    && SymbolEqualityComparer.Default.Equals(declarator.Symbol.Type, read.Property.Type))
                {
                    candidates[declarator.Symbol] = new Candidate(read, GetOwner(read));
                }
            }
        }

        return candidates;
    }

    private static void MarkUses(
        OperationBlockAnalysisContext context,
        Dictionary<ILocalSymbol, Candidate> candidates,
        INamedTypeSymbol timeSpanType)
    {
        foreach (var block in context.OperationBlocks)
        {
            foreach (var operation in block.DescendantsAndSelf())
            {
                if (operation is ILocalReferenceOperation reference)
                {
                    MarkUse(reference, candidates, timeSpanType);
                }
            }
        }
    }

    private static void MarkUse(
        ILocalReferenceOperation reference,
        Dictionary<ILocalSymbol, Candidate> candidates,
        INamedTypeSymbol timeSpanType)
    {
        if (!candidates.TryGetValue(reference.Local, out var candidate))
        {
            return;
        }

        if (IsElapsedSubtrahend(reference, candidate, timeSpanType, out var subtraction) && subtraction is not null)
        {
            candidate.Subtractions.Add(subtraction.Syntax.GetLocation());
        }
        else
        {
            candidate.Disqualified = true;
        }
    }

    private static void ReportCandidates(
        OperationBlockAnalysisContext context,
        Dictionary<ILocalSymbol, Candidate> candidates)
    {
        foreach (var candidate in candidates.Values)
        {
            if (candidate.Disqualified || candidate.Subtractions.Count is 0)
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                Rule,
                candidate.Read.Syntax.GetLocation(),
                candidate.Subtractions));
        }
    }

    private static bool IsElapsedSubtrahend(
        ILocalReferenceOperation reference,
        Candidate candidate,
        INamedTypeSymbol timeSpanType,
        out IBinaryOperation? subtraction)
    {
        subtraction = null;
        if (reference.Parent is not IBinaryOperation { OperatorKind: BinaryOperatorKind.Subtract } binary
            || !ReferenceEquals(binary.RightOperand, reference)
            || binary.LeftOperand is not IPropertyReferenceOperation { Instance: null } left
            || !SymbolEqualityComparer.Default.Equals(left.Property, candidate.Read.Property)
            || !SymbolEqualityComparer.Default.Equals(binary.Type, timeSpanType)
            || !ReferenceEquals(GetOwner(binary), candidate.Owner))
        {
            return false;
        }

        subtraction = binary;
        return true;
    }

    private static bool IsWallClockRead(IPropertyReferenceOperation read, INamedTypeSymbol dateTimeOffsetType)
    {
        var property = read.Property;
        if (!property.IsStatic || read.Instance is not null)
        {
            return false;
        }

        return (property.ContainingType?.SpecialType is SpecialType.System_DateTime
                || SymbolEqualityComparer.Default.Equals(property.ContainingType, dateTimeOffsetType))
            && (string.Equals(property.Name, UtcNowName, StringComparison.Ordinal)
                || string.Equals(property.Name, NowName, StringComparison.Ordinal));
    }

    private static IOperation? GetOwner(IOperation operation)
    {
        for (var current = operation.Parent; current is not null; current = current.Parent)
        {
            if (current is IAnonymousFunctionOperation or ILocalFunctionOperation)
            {
                return current;
            }
        }

        return null;
    }

    private sealed class Candidate(IPropertyReferenceOperation read, IOperation? owner)
    {
        internal IPropertyReferenceOperation Read { get; } = read;

        internal IOperation? Owner { get; } = owner;

        internal List<Location> Subtractions { get; } = [];

        internal bool Disqualified { get; set; }
    }
}
