---
name: research-analyzer-candidates
description: Search the public web for developer articles on C# and .NET 10, .NET 11, and later releases. Use when surveying recommended patterns or language features that improve performance, reliability, or defensive security, or when turning verified gaps into analyzer and code fix candidates.
---

# C# and .NET Analyzer Candidate Research

Search for recommended coding practices and C# language features that improve performance, reliability, or defensive security in .NET 10, .NET 11, and later releases. Aim to read at least 10 distinct articles. Turn verified coverage gaps into candidate entries. Look for as many behavior-preserving code fixes as the evidence supports.

## Source Search

1. Read the [open register](../../../lode/dotnet/analyzer-candidates/index.md), the [catalog of settled rules](../../../lode/dotnet/analyzer-candidates/catalog.md), and the [reviewed sources ledger](../../../lode/dotnet/analyzer-candidates/reviewed-sources.md). Check [repository guidance](../../../AGENTS.md#automatic-defect-repair) and the [E128 analyzer rule list](../../../src/E128.Analyzers/README.md). Use the [Lode map](../../../lode/lode-map.md) to find prior sweeps and avoid repeating findings.
2. Read the reviewed sources ledger before search. Remove the fragment, query string, scheme, host case, a leading `www.`, and a trailing slash when you compare URLs. Skip every page that matches a row with status `read`, `unreachable`, or `unverified`. Count distinct Host values. Every sweep must read at least 10 new articles and aim for at least five hosts that no row lists. Report the new host count and any shortfall.
3. Run general web searches without domain filters. Use public API and feature names in queries. Keep private code and project details out of queries. Search separately for .NET 10, .NET 11, and later releases with published guidance. Also search by C# language version and feature name. Include independent developer blogs, practitioner write-ups, and library maintainer posts. Use Microsoft Learn, release notes, and language specifications to verify API contracts and feature availability. An official-docs-only search does not meet the article goal.
4. Prefer articles from the past two years. Search across allocations, collections, parsing, I/O, concurrency, failure handling, disposal, and defensive security. Read original articles and count each once. Use API references, source diffs, and public call sites as supporting evidence rather than counting them as articles.
5. Record each article's title, author, publication date, and link. Verify the minimum target framework and C# version separately. Label preview features and distinguish measured results from recommendations. Report topics or release versions for which you found no usable articles.
6. Add one row to the reviewed sources ledger for each page you read. Record the URL, host, title, author, publication date, review date, sweep file link, and status. Mark a failed fetch `unreachable` and an unverifiable source `unverified`. Update the row in place when metadata changes. Keep the ledger in the same commit as the sweep record.

## Coverage and Fix Safety

1. Extract one statically detectable code shape at a time. State what must report and what must stay silent. Skip runtime improvements that need no source change.
2. Check the [C# compiler messages](https://learn.microsoft.com/dotnet/csharp/language-reference/compiler-messages/), [.NET quality rules](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/), [.NET style rules](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/style-rules/), and relevant third-party and E128 rules. Include disabled rules. Extend an existing rule when its scope fits, and keep only the uncovered shape when coverage is partial.
3. Verify public call sites separately from article examples. Where practical, compile a minimal fixture with relevant diagnostics enabled. Record the target framework and separate observed results from source-only evidence. For security topics, use defensive guidance and benign configuration fixtures. Skip exploit reproduction and cryptanalysis.
4. For each fix, check symbol binding, framework availability, and observable behavior. Verify relevant outputs, evaluation order, side effects, exceptions, and nullable flow. If the fix can change a trust decision, wire format, or program behavior, record a diagnostic candidate without an automatic fix. State why.

## Register and Evidence

Deduplicate against the open register, the settled rule catalog, and the declined shapes linked from the register. Follow the register's scoring, evidence, and size rules. Add a sighting to an existing row when it matches. Keep incomplete leads at the status their evidence supports. Do not implement analyzers or fixes as part of this survey.

Report sources read, candidates added or updated, safe code fix opportunities, and gaps that need more evidence. Separate measurements from functional checks. If you cannot verify a source or reach the article target, state what you checked and what remains.
