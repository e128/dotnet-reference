# Consumer Harvest: 2026-12-05
*Updated: 2026-12-09T18:01:36Z*

This harvest reads the consumer repository from 2026-11-27 to 2026-12-05. It
covers the watch dedupe work, the extraction options refactor, the plain output
CLI, and the instruction tier. The read looks for a repeated shape that a Roslyn
rule can detect at build time. The prior read is
[consumer-review-sweep.md](consumer-review-sweep.md).

## Shipped Rules

The 2026-12-05 batch ships all five shapes in E128.Analyzers 3.13.0.

| Shape                                                                    | Score | Result  | Evidence                |
| ------------------------------------------------------------------------ | ----- | ------- | ----------------------- |
| A `\s` escape in a `Multiline` regex crosses the line boundary           | 5/5   | E128273 | 170 patterns in 21 files |
| A directory enumeration runs synchronously inside an `async` method      | 4/5   | E128274 | 6 sites in 5 files      |
| E128001 reports a string that exists only for a string-only API          | 4/5   | E128001 | 23 suppressions         |
| E128045 reports `Console` use in an entry point or a terminal adapter    | 4/5   | E128045 | 8 suppressions          |
| E128093 reports a sync DB call in a synchronous-only override            | 3/5   | E128093 | 6 suppressions          |

## Detail: Whitespace Escape In A Multiline Pattern

A `\s` escape matches `\r` and `\n`. A pattern with `RegexOptions.Multiline`
matches `^` and `$` at a line boundary. A leading `^\s*` can therefore start a
match on the previous line, and a trailing `\s*$` can consume the next line.
The pattern is not line-scoped. Use `[ \t]` for the horizontal whitespace.

```csharp
[GeneratedRegex(@"^\s*https?://\S+\s*$", RegexOptions.Multiline, RegexTimeouts.Default)]
private static partial Regex UrlLine { get; }
```

**Gap before the rule.** MA0110 requires the source generator, and E128011
requires a timeout. E128264 and E128265 cover backtracking. Sonar S6444 requires
a timeout. No installed rule read the whitespace class against the options.

**Detection.** E128273 reads a `[GeneratedRegex]` attribute and a
`new Regex(pattern, options)` creation. It reports a `\s` escape in a constant
pattern when `RegexOptions.Multiline` is set. A `\S` escape, an escaped
backslash, and a non-constant pattern stay silent. No code fix applies, because
the correct class depends on the intent.

**Evidence.** 170 `RegexOptions.Multiline` patterns in 21 files under `src/`
carry a `\s` escape. 167 of them contain `\s*` or `\s+`. Representative files:
`MarkdownCleaner.cs`, `MarkdownLineFilter.cs`, `MarkdownPostProcessor.cs`, and
`ContentFilter.cs`. The consumer rule file `.claude/rules/analyzer-rules.md`
states the convention by hand.

**Source.** `consumer harvest 2026-12-05`.

## Detail: Sync Directory Enumeration In An Async Method

`DirectoryInfo.GetFiles`, `EnumerateFiles`, and `GetDirectories` block the
calling thread. The work grows with the directory size. The type has no async
sibling, so CA1849 gives no signal. E128092 covers `System.IO.File` only, and it
reports the opposite case: a sync call in a method that is not async.

```csharp
internal async Task<WatchImageDto[]> GetImagesAsync(CancellationToken cancellationToken)
{
    var imageFiles = imagesDir.GetFiles();
    var nameIndex = await ImageNameIndex.LoadAsync(imagesDir);
    // ...
}
```

**Detection.** E128274 resolves the receiver to `System.IO.DirectoryInfo` or
`System.IO.Directory` and the member name against the enumeration set. It walks
to the containing method, local function, or lambda and reports when that
context is `async`. No code fix applies. The safe fix is a caller decision
between a thread-pool hop and a streaming walk.

**Evidence.** Six async methods across five files:
`DashboardImagesService.GetImagesAsync` and `LoadStoredImagesAsync`,
`WatchDashboardService.FindSimilarToLatestSynthesisAsync`,
`StateReconciler.ReconcileAsync`,
`ImagesCommandHandler.BuildImageDtosAsync`, and
`WeaveWriter.SelectCategoryCoreAsync`. The gallery relay command calls the first
on the UI context, so a large store blocks the UI.

**Source.** `consumer harvest 2026-12-05`.

## Detail: E128001 String-Only Boundary

Before the narrowing, `FileSystemPathAnalyzer.ReportNamePatternMatches` reported
every string parameter whose name looked like a path. The usage branch ran
separately. The name branch fired on a parameter that only crossed a boundary
which requires a string. Twenty-three suppressions named three boundary
families: an API that requires a string, a database column, and a user path
forwarded to another layer.

```csharp
// Reported before the narrowing, but Playwright demands a string path.
internal Task<string> FetchAsync(string url)
{
    return fetcher.FetchAsync(url, null, CancellationToken.None);
}

// Reported before the narrowing, but the value is a database column.
[SuppressMessage("Design", "E128001:Use FileInfo or DirectoryInfo",
    Justification = "newPath is a database column value")]
void Rename(string newPath) { }
```

**Gap before the rule.** E128001 owned the declaration shape, and its name
branch had no usage test.

**Detection.** E128001 reports only a path that reaches a `FileInfo`,
`DirectoryInfo`, `StreamReader`, `StreamWriter`, or `FileStream` constructor.
It stays silent when the string only feeds a `File.*` or `Directory.*` static
call, which accepts no `FileInfo`. A bodyless member, an abstract member, and an
interface member stay silent, because no body can prove the use. A record
positional parameter still reports by name.

**Evidence.** 23 suppressions in the consumer repository: 13 `#pragma` and 10
`[SuppressMessage]`. Files include `PlaywrightPageFetcher.Browser.cs`,
`RelateService.cs`, `FileRepository.cs`, and `WeaveWriter.cs`. The justifications
name the same string-only boundary. Score: frequency 2, gap 0, expressibility 1,
value 1.

**Source.** `consumer harvest 2026-12-05`.

## Detail: E128045 Entry Point And Terminal Adapter

E128045 reports direct `System.Console` use with no code fix. Eight suppressions
name two families. The first is a program entry point that runs before the
container exists, or that detects output redirection. The second is the adapter
that implements the repository terminal abstraction, where `Console` is the
backing implementation.

```csharp
// Entry point: the logger is not built yet.
#pragma warning disable E128045
Console.Error.WriteLine(message);
#pragma warning restore E128045

// Terminal adapter: Console is the backing implementation.
#pragma warning disable E128045
public sealed class XenoAtomTerminalPrompt : ITerminalPrompt
{
    public string ReadLine() => Console.ReadLine() ?? string.Empty;
}
#pragma warning restore E128045
```

**Exemption.** E128045 stays silent in top-level statements, in a type named
`Program`, and in a type that implements `Example.Rendering.ITerminalWriter` or
`Example.Rendering.ITerminalPrompt`.

**Evidence.** Eight suppressions across `CorpusMcp/Program.cs`,
`TravelSearch/Program.cs`, `AdoReports/Program.cs`, `Harvest/Program.cs`,
`Example.Rendering/XenoAtomTerminalPrompt.cs` (three sites), and
`Harvest/Commands/WeaveCommand.Subcommands.cs`. The 2026-11-27 file-based-apps
probe first named the single-file JSON tool. Score: frequency 2, gap 0,
expressibility 1, value 1.

**Source.** `consumer harvest 2026-12-05`, extending the earlier
`session friction` row.

## Detail: E128093 Synchronous-Only Override Chain

E128093 reports a sync `DbConnection` or `DbCommand` call. Six suppressions sit
in one call chain that starts at
`SqliteTelemetryExporter.Export`. That method overrides
`OpenTelemetry.BaseExporter<Activity>.Export`, which has no async override
point. The same family covers `IDisposable.Dispose` in `ConnectionFactory`.

```csharp
[SuppressMessage("Reliability", "E128093:Use the async DbCommand overload",
    Justification = "Overrides BaseExporter.Export, a synchronous-only SDK contract")]
public override ExportResult Export(in Batch<Activity> batch)
{
    // A synchronous writer feeds this override.
}
```

**Exemption.** E128093 stays silent when the containing method overrides a base
member, or implements an interface member, whose type declares no `Async`
sibling. A synchronous-only contract such as `BaseExporter<T>.Export` or
`IDisposable.Dispose` has no async remedy.

**Evidence.** Six suppressions across `SqliteTelemetryExporter.cs`,
`TelemetrySchema.cs`, `RetentionPolicy.cs`, and `ConnectionFactory.cs`. Score:
frequency 1, gap 0, expressibility 1, value 1.

**Source.** `consumer harvest 2026-12-05`.

## Declined

- **E128152 output-bound nested loops.** Eleven suppressions name a loop whose
  cost is the output itself, or a walk bounded by a caller constant. The rule
  ships a suppression code action with a justification comment, so the escape
  hatch works as designed. The constant-bounded loop is already exempt when the
  bound is a literal. Score 2/5. Revisit when a fifth bounded-walk site lands.
- **E128080 `ChunkSize` on a text chunker.** `ChunkSize` is a character count in
  `ChunkingOptions` and `IndexOptions`. `BufferSize` is a character buffer in
  `AdoClient`. The suffix is a byte size in other repositories. The remaining
  suppressions are database DTOs and a GC counter, which need a mapping marker.
  Score 2/5.
- **SQLite `ExecuteScalarAsync` NULL assertion.** A direct cast or an equality
  assert fails on `DBNull.Value` already. The rule would improve only the
  message. Score 2/5.
- **E128049 `DynamicallyAccessedMembers` justification.** The rule is designed to
  require a written justification. Six suppressions follow that design. Score
  1/5.

## Evidence Window

- The consumer tree on 2026-12-05, including the watch dedupe code and the
  extraction options refactor.
- Fix commits `fdacb21d2`, `7b8faaf81`, and `9939a9b43`, from 2026-11-29 to
  2026-12-04.
- Suppression counts from `src/`, read with `rg` on 2026-12-05.

## Related

- [index.md](index.md): the open register
- [catalog.md](catalog.md): the shipped rules
- [consumer-review-sweep.md](consumer-review-sweep.md): the 2026-11-27 read
- [skipped-decisions.md](skipped-decisions.md): the settled declines
