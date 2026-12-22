using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Architecture.Tests;

/// <summary>
///     Ratchets the length of every source file. A file above the ceiling needs a baseline entry with
///     its current length. The entry records an accepted size instead of hiding an unbounded file,
///     and a file that grows past its entry fails the gate. Split the file, or raise the entry in the
///     same change that justifies the growth.
/// </summary>
public sealed class FileLengthTests
{
    private const int Ceiling = 400;

    private static readonly FrozenDictionary<string, int> Accepted =
        new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["src/E128.Analyzers.CodeFixers/Design/DirectHttpClientInstantiationCodeFixProvider.cs"] = 532,
            ["src/E128.Analyzers.CodeFixers/Design/ImplicitStateMachineCodeFixProvider.cs"] = 600,
            ["src/E128.Analyzers.CodeFixers/Design/UnionSwitchDiscardArmCodeFixProvider.cs"] = 424,
            ["src/E128.Analyzers.CodeFixers/FixSyntax.cs"] = 528,
            ["src/E128.Analyzers.CodeFixers/Performance/ConcurrentDictionaryGetOrAddClosureCodeFixProvider.cs"] = 458,
            ["src/E128.Analyzers.CodeFixers/Performance/LargeStructByValueCodeFixProvider.cs"] = 663,
            ["src/E128.Analyzers/Design/ImplicitStateMachineAnalyzer.Model.cs"] = 804,
            ["src/E128.Analyzers/Design/ImplicitStateMachineAnalyzer.Recording.cs"] = 820,
            ["src/E128.Analyzers/Design/ImplicitStateMachineAnalyzer.cs"] = 460,
            ["src/E128.Analyzers/Design/OptionsValidationMissingAnalyzer.cs"] = 580,
            ["src/E128.Analyzers/FileSystem/FileSystemPathAnalyzer.cs"] = 413,
            ["src/E128.Analyzers/LoopContext.cs"] = 411,
            ["src/E128.Analyzers/Performance/ComplexityCeilingAnalyzer.cs"] = 580,
            ["src/E128.Analyzers/Performance/IndexOfAnyLoopAnalyzer.cs"] = 516,
            ["src/E128.Analyzers/Performance/ParallelForPerItemBodyAnalyzer.cs"] = 490,
            ["src/E128.Analyzers/Performance/ReadonlyFieldLoopHoistAnalyzer.cs"] = 480,
            ["src/E128.Analyzers/Reliability/AppSettingsKeyReader.cs"] = 459,
            ["src/E128.Analyzers/Reliability/BlockingTaskWaitAnalyzer.cs"] = 427,
            ["src/E128.Analyzers/Reliability/CaptiveDependencyAnalyzer.cs"] = 742,
            ["src/E128.Analyzers/Reliability/CrossTreeSemanticModelAnalyzer.cs"] = 605,
            ["src/E128.Analyzers/Reliability/DiskIoCatalog.cs"] = 683,
            ["src/E128.Analyzers/Reliability/DiskRoundtripAnalyzer.cs"] = 608,
            ["src/E128.Analyzers/Reliability/ForeignTaskAwaitAnalyzer.cs"] = 442,
            ["src/E128.Analyzers/Reliability/GeneratedRegexAnalyzer.cs"] = 468,
            ["src/E128.Analyzers/Reliability/GeneratedRegexBacktrackingHelpers.cs"] = 412,
            ["src/E128.Analyzers/Reliability/GeneratedRegexHelpers.cs"] = 1171,
            ["src/E128.Analyzers/Reliability/HandRolledProcessCaptureAnalyzer.cs"] = 437,
            ["src/E128.Analyzers/Reliability/MainThreadTypeUsageWithoutGuardAnalyzer.cs"] = 462,
            ["src/E128.Analyzers/Reliability/PlaceholderAwaitAnalyzer.cs"] = 402,
            ["src/E128.Analyzers/Reliability/StackAllocSafetyAnalyzer.cs"] = 586,
            ["src/E128.Analyzers/Reliability/UnregisteredServiceResolveAnalyzer.cs"] = 481,
            ["src/E128.Analyzers/Security/FipsRsaKeySizeAnalyzer.cs"] = 724,
            ["src/E128.Analyzers/Security/FipsSymbolHelpers.BufferLength.cs"] = 410,
            ["src/E128.Analyzers/Security/FipsSymbolHelpers.cs"] = 888,
            ["src/E128.Analyzers/Security/FipsUnapprovedHashAnalyzer.cs"] = 607,
            ["src/E128.Analyzers/Security/HardcodedSecretAnalyzer.cs"] = 444,
            ["src/E128.Analyzers/Security/HttpBodyReadWithoutSizeBoundAnalyzer.cs"] = 796,
            ["src/E128.Analyzers/Security/InsecureRandomInCryptoContextAnalyzer.cs"] = 572,
            ["src/E128.Analyzers/Security/LogPathLeakAnalyzer.cs"] = 407,
            ["src/E128.Analyzers/Security/PathContainmentPrefixAnalyzer.cs"] = 1047,
            ["src/E128.Analyzers/Security/RecursiveDeleteRootAnalyzer.cs"] = 1114,
            ["src/E128.Analyzers/Security/TimingSafeComparisonAnalyzer.cs"] = 752,
            ["src/E128.Analyzers/Security/UncontainedRootJoinAnalyzer.cs"] = 406,
            ["src/E128.Analyzers/Security/UnvalidatedJwtIdentityAnalyzer.cs"] = 1029,
            ["src/E128.Analyzers/Testing/LowValueTestAnalyzer.Signals.cs"] = 603,
            ["src/E128.Analyzers/Testing/LowValueTestAnalyzer.cs"] = 450
        }.ToFrozenDictionary(StringComparer.Ordinal);

    [Fact]
    [Trait("Category", "CI")]
    public async Task SourceFilesDoNotExceedTheirRecordedLength()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var offenders = ImmutableArray.CreateBuilder<string>();

        foreach (var file in RepositoryLayout.SourceFiles())
        {
            var relative = Path.GetRelativePath(RepositoryLayout.Root, file);
            var actual = await CountLinesAsync(file, cancellationToken);
            var allowed = Accepted.TryGetValue(relative, out var recorded) ? recorded : Ceiling;
            if (actual > allowed)
            {
                offenders.Add(relative
                              + ": "
                              + actual.ToString(CultureInfo.InvariantCulture)
                              + " lines, allowed "
                              + allowed.ToString(CultureInfo.InvariantCulture)
                              + ". Split the file, or raise its entry in FileLengthTests after review.");
            }
        }

        Assert.True(offenders.Count is 0, string.Join(Environment.NewLine, offenders.ToImmutable()));
    }

    private static async Task<int> CountLinesAsync(string file, CancellationToken cancellationToken)
    {
        var count = 0;
        await foreach (var line in File.ReadLinesAsync(file, cancellationToken))
        {
            _ = line;
            count++;
        }

        return count;
    }
}
