# Reviewed Sources
*Updated: 2026-12-30T00:45:37Z*

This ledger is the single source of truth for pages checked during analyzer candidate research.
Record each page once, even if it yields no candidate. Keep findings in the [candidate queue](index.md).

Use `https://`, lowercase the host, and remove a leading `www.`.
Remove the query, fragment, and trailing slashes. Preserve path case.
These rules define page identity for this ledger, not URL equivalence on the web.
Use `read`, `unreachable`, or `unverified` as the status.

1. Before you fetch a page, run `scripts/sweep-sources.sh seen URL...`.
2. Skip a `seen` result. If you retry a source on purpose, update its existing row.
3. For a `new` result, use the URL that the command prints as the ledger key.
4. After you add or edit rows, run `scripts/sweep-sources.sh check`.

The lookup returns 0 if all URLs are new, 1 if any match, and 2 on invalid input or ledger data.
Run `scripts/sweep-sources.sh hosts` to count pages by host.

|URL|Title|Author|Published|Status|
|---|---|---|---|---|
|https://devblogs.microsoft.com/dotnet/performance-improvements-in-net-10|Performance Improvements in .NET 10|Stephen Toub|2025-09-10|read|
|https://mijailovic.net/2025/04/10/memory-optimizations|Optimizing memory usage with modern .NET features|Nemanja Mijailovic|2025-04-10|read|
|https://mijailovic.net/2025/05/14/high-performance-strings|High-performance string formatting in .NET|Nemanja Mijailovic|2025-05-14|read|
|https://guillaume.techene.net/en/2025/03/finding-and-optimizing-code-performance-in-csharp|Finding and optimizing code performance issues in C#|Guillaume Téchené|2025-03-14|read|
|https://developersvoice.com/blog/dotnet/c-sharp-high-performance-memory-management|Memory Management Masterclass in .NET|developersvoice|2025-11-12|read|
|https://gingter.org/2025/11/21/best-practices-logging-dotnet|Logging in .NET|Sebastian Gingter|2025-11-21|read| <!-- prose-lint-exempt: article URL -->
|https://jkrussell.dev/blog/system-text-json-vs-newtonsoft-json-benchmark|System.Text.Json vs Newtonsoft.Json in .NET 10|John Russell|2025-09-16|read|
|https://andrewlock.net/creating-a-pooled-dependency-injection-lifetime|Creating a pooled dependency injection lifetime|Andrew Lock|2025-04-29|read|
|https://andrewlock.net/going-beyond-singleton-scoped-and-transient-lifetimes|Going beyond singleton, scoped, and transient lifetimes|Andrew Lock|2025-04-22|read|
|https://jit.team/multithreaded-work-synchronization-in-c-net-part-2|Multithreaded Work Synchronization in C#/.NET Part 2|Jit Team|2025-02-17|read|
|https://dev.to/ben-witt/a-critical-look-at-cancellation-management-in-net-applications-1kfg|A Critical Look at Cancellation Management in .NET Applications|Ben Witt|2025-01-29|read|
|https://sergeyteplyakov.github.io/Blog/production_investigations/2025/01/06/Timers_Finalizers_And_Memory_Leaks.html|Timers, Finalizers and Memory Leaks|Sergey Teplyakov|2025-01-06|read|
|https://sergeyteplyakov.github.io/Blog/production_investigations/2025/02/26/Finalizers_are_tricker_than_you_might_think_p1.html|Finalizers are trickier than you might think Part 1|Sergey Teplyakov|2025-02-26|read|
|https://cheatsheetseries.owasp.org/cheatsheets/DotNet_Security_Cheat_Sheet.html|OWASP DotNet Security Cheat Sheet|OWASP|Current|read|
|https://dev.to/shahed1bd/how-to-secure-your-c-applications-best-practices-code-examples-mc2|How to Secure Your C# Applications|shahed1bd|2025-09-25|read| <!-- prose-lint-exempt: article URL -->
|https://gsantana.dev/en-us/blog/resilient-dotnet-api-polly|Building a Resilient .NET API with Polly|gsantana|2025-12-20|read|
|https://matthewedmondson.com/blog/reducing-gc-pressure-in-dotnet-with-arraypool-and-span|Reducing GC Pressure in .NET with ArrayPool and Span|Matt Edmondson|2025-09-15|read|
|https://devblogs.microsoft.com/dotnet/circuit-breaker-policy-finetuning-best-practice|Circuit Breaker Policy Fine-tuning|Xin Lyu|2025-05-27|read| <!-- prose-lint-exempt: article URL -->
|https://the-runtime.dev/articles/string-interpolation-performance|String Interpolation and Performance in C#|the-runtime.dev|2025-06-16|read|
|https://uspenskiy.tech/blog/002-async2|async2|Stepan Uspenskiy|2025-07-21|read|
|https://giorgi.dev/dotnet/finding-hidden-performance-problems-in-dotnet|Finding hidden performance problems in .NET|Giorgi Dalakishvili|unknown|read|
|https://giorgi.dev/database/duckdb-net-1-5-6-1-data-reader-performance|Data reader performance|Giorgi Dalakishvili|unknown|read|
|https://giorgi.dev/database/duckdb-net-1-5-6-1-appender-performance|Appender performance|Giorgi Dalakishvili|unknown|read|
|https://giorgi.dev/database/duckdb-net-1-5-6-1-decimal-performance|Decimal performance|Giorgi Dalakishvili|unknown|read|
|https://giorgi.dev/database/duckdb-net-1-5-6-1-function-performance|Function performance|Giorgi Dalakishvili|unknown|read|
|https://giorgi.dev/database/duckdb-net-1-5-6-1-store-forwarding-stall|Store-forwarding stall|Giorgi Dalakishvili|unknown|read|
|https://devblogs.microsoft.com/dotnet/performance-improvements-in-net-11|Performance Improvements in .NET 11|Stephen Toub|2026-09-15|read|
|https://devblogs.microsoft.com/dotnet/dotnet-10-networking-improvements|.NET 10 Networking Improvements|.NET Team|2025-12-08|read|
|https://devblogs.microsoft.com/dotnet/dotnet-9-networking-improvements|.NET 9 Networking Improvements|.NET Team|2025-02-06|read|
|https://devblogs.microsoft.com/dotnet/improving-csharp-memory-safety|Improving C# Memory Safety|Richard Lander|2026-05-21|read|
|https://devblogs.microsoft.com/dotnet/process-api-improvements-in-dotnet-11|Process API Improvements in .NET 11|Adam Sitnik|2026-05-13|read|
|https://devblogs.microsoft.com/dotnet/preparing-for-dotnet-10-gc|Preparing for the .NET 10 GC (DATAS)|Maoni|2025-10-08|read|
|https://devblogs.microsoft.com/dotnet/high-performance-distributed-caching-dotnet-postgres-azure|High-Performance Distributed Caching with .NET and Postgres on Azure|Jared Meade|2026-04-28|read|
|https://andrewlock.net/invariant-culture-string-interpolation-with-interpolatedstringhandler|Invariant culture string interpolation with InterpolatedStringHandler|Andrew Lock|2026-11-24|read|
|https://andrewlock.net/understanding-lazy-thread-safety-modes|Understanding Lazy thread safety modes|Andrew Lock|2026-11-03|read|
|https://andrewlock.net/exploring-the-dotnet-11-preview-3-avoiding-tostring-allocations-with-stringbuilder-movechunks|Avoiding ToString allocations with StringBuilder.MoveChunks|Andrew Lock|2026-06-23|read|
|https://andrewlock.net/exploring-the-dotnet-11-preview-6-automatic-csrf-protection-based-on-fetch-metadata-http-headers|Automatic CSRF protection based on Fetch Metadata headers|Andrew Lock|2026-08-04|read|
|https://andrewlock.net/removingbyte-array-allocations-in-dotnet-framework-using-readonlyspan-t|Removing byte array allocations using ReadOnlySpan|Andrew Lock|2026-04-21|read|
|https://andrewlock.net/exploring-the-dotnet-11-preview-7-the-pain-of-serializing-unions-and-closed-class-hierarchies-with-system-text-json|Serializing unions and closed class hierarchies with System.Text.Json|Andrew Lock|2026-09-01|read|
|https://sergeyteplyakov.github.io/Blog/2025/03/27/Finalizers_are_tricker_than_you_might_think_p2.html|Finalizers are trickier than you might think Part 2|Sergey Teplyakov|2025-03-27|read|
|https://sergeyteplyakov.github.io/Blog/csharp/2025/01/28/The_Dangers_Of_Async_Void.html|The Dangers of Async Void|Sergey Teplyakov|2025-01-28|read|
|https://blog.maartenballiauw.be/posts/2026-06-16-discriminated-unions-in-csharp-for-real-this-time|Discriminated unions in C# 15: the union keyword in .NET 11|Maarten Balliauw|2026-06-16|read|
|https://nestenius.se/net/whats-new-in-asp-net-core-authentication-in-net-11|What is new in ASP.NET Core authentication in .NET 11|Tore Nestenius|2026-10-25|read|
|https://devblogs.microsoft.com/dotnet/explore-csharp-15|Explore new features available in C# 15 preview|Bill Wagner|2026-08-24|read|
|https://devblogs.microsoft.com/dotnet/routing-and-failover-for-microsoft-extensions-ai|Routing and Failover for Microsoft.Extensions.AI|Joshua Yue|2026-08-13|read|
|https://laurentkempe.com/2026/02/14/exploring-net-11-preview-1-runtime-async-a-dive-into-the-future-of-async-in-net|Exploring .NET 11 Preview 1 Runtime Async|Laurent Kempé|2026-02-14|read|
|https://dev.to/ssukhpinder/when-searchvalues-actually-pays-off-310l|When SearchValues<T> Actually Pays Off|Sukhpinder Singh|2026-07-25|read|
|https://dev.to/ssukhpinder/the-whenany-drain-loop-can-finally-retire-144c|The WhenAny Drain Loop Can Finally Retire|Sukhpinder Singh|2026-07-28|read|
|https://dev.to/ssukhpinder/one-unbounded-channel-188-mb-of-regret-598f|One Unbounded Channel, 188 MB of Regret|Sukhpinder Singh|2026-07-27|read|
|https://dev.to/alexey_popov/high-performance-net-reducing-garbage-collector-overhead-by-cutting-allocations-295l|High-Performance .NET: Reducing Garbage Collector Overhead by Cutting Allocations|Alexey Popov|2026-09-16|read|
|https://dev.to/ssukhpinder/78-mb-of-keys-i-allocated-just-to-throw-away-50mn|7.8 MB of Keys I Allocated Just to Throw Away|Sukhpinder Singh|2026-08-04|read|
|https://dev.to/ssukhpinder/i-hashed-every-word-twice-to-count-it-once-1mg9|I Hashed Every Word Twice to Count It Once|Sukhpinder Singh|2026-08-04|read|
|https://dev.to/ssukhpinder/your-json-array-was-streaming-all-along-162j|Your JSON Array Was Streaming All Along|Sukhpinder Singh|2026-07-26|read|
|https://dev.to/ssukhpinder/your-request-timeout-is-a-polite-suggestion-3c6c|Your Request Timeout Is a Polite Suggestion|Sukhpinder Singh|2026-07-27|read|
|https://dev.to/ssukhpinder/one-taskrun-quietly-killed-the-backgroundservice-startup-footgun-4b70|One Task.Run Quietly Killed the BackgroundService Startup Footgun|Sukhpinder Singh|2026-07-26|read|
|https://dev.to/ssukhpinder/my-robotstxt-was-paying-full-pipeline-price-1f5|My /robots.txt Was Paying Full Pipeline Price|Sukhpinder Singh|2026-10-25|read|
|https://dev.to/ssukhpinder/my-output-cache-served-the-wrong-price-for-an-afternoon-4ge8|My Output Cache Served the Wrong Price for an Afternoon|Sukhpinder Singh|2026-12-18|read|
|https://dev.to/mrviduus/behind-cloudflare-and-nginx-all-my-users-had-the-same-ip-3hae|Behind Cloudflare and nginx, All My Users Had the Same IP|Vasyl|2026-10-06|read|
|https://dev.to/chethanramaswamy/aspnet-core-authentication-authorization-explained-what-to-use-when-and-how-to-ship-it-safely-fo2|ASP.NET Core Authentication and Authorization Explained|Chethan Ramaswamy|2026-11-02|read|
|https://dev.to/granttotinov/jpeg-header-php-payload-why-i-built-uploadguard-for-aspnet-core-uploads-445d|JPEG header, PHP payload: why I built UploadGuard for ASP.NET Core uploads|Grant Totinov|2026-11-15|read|
|https://dev.to/_stefano_pinato/the-pitfalls-of-configuring-openiddict-from-scratch-what-can-go-wrong-11d5|The pitfalls of configuring OpenIddict from scratch: what can go wrong|Stefano Pinato|2026-07-22|read|
|https://dev.to/alinabi19/10-aspnet-core-api-performance-mistakes-that-hurt-scalability-5h04|10 ASP.NET Core API Performance Mistakes That Hurt Scalability|alinabi19|2026-03-11|read|
|https://david.gardiner.net.au/2026/03/csharp-field-keyword|Best of C# 14: field keyword|David Gardiner|2026-03-10|read| <!-- prose-lint-exempt: article title -->
|https://ladeak.net/posts/extension-members-14|Extension Members in C# 14|Laszlo|2026-04-19|read|
|https://blog.ladeak.net/posts/object-stack-allocation|Object Stack Allocation in .NET 10|Laszlo|2026-03-30|read|
|https://steven-giesel.com/blogPost/c518e8d6-54b4-407f-af82-e79e0889bc03/net-10-performance-edition|.NET 10 Performance Edition|unknown|2025-06-16, updated|read|
|https://pyrzyk.net/dotnet-11-jit-performance-measured|.NET 11 vs .NET 10 performance: seven JIT benchmarks|Łukasz Pyrzyk|2026-12-08|read|
|https://c-sharpcorner.com/article/net-10-performance-battle-span-t-vs-array-vs-list-t-real-c-sharp-benchmarks|.NET 10 Performance Battle: Span vs Array vs List|Harshil Malvi|2026-09-03|read|
|https://renode.space/blog/dotnet-httpclient-socket-exhaustion-and-ihttpclientfactory|HttpClient socket exhaustion in .NET|RE:NODE Team|2026-11-05|read|
|https://devskillsunlock.com/blog/http-resilience-in-net-part-3-connection-pooling-httpclient-lifetime|HTTP Resilience in .NET (Part 3): Connection Pooling and HttpClient Lifetime|Romain Ottonelli Dabadie|2026-07-09|read|
|https://berry9.com/blog/dotnet-core-csharp-security-pitfalls|.NET Core and C# Security Pitfalls|Thimmagurudu Bathini|2026-12-01|read|
|https://khalidabuhakmeh.com/posts/collection-expression-arguments-csharp-15|Collection Expression Arguments Fix the Comparer Problem in C# 15|Khalid Abuhakmeh|2026-10-13|read|
|https://edandersen.com/p/the-best-11-new-features-in-net-11|The Best 11 New Features in .NET 11 and C# 15|Ed Andersen|2026-09-26|read| <!-- prose-lint-exempt: article title -->
|https://blog.nimblepros.com/blogs/csharp-15-smaller-features|The Rest of C# 15: The Smaller Features Worth Knowing|Barret Blake|2026-11-03|read|
|https://steven-giesel.com/blogPost/441e0a21-9869-49e4-beac-b30bb9f9494c/collection-expression-arguments-in-c-15-are-out|Collection Expression Arguments in C# 15 are "out"|unknown|2026-02-12, updated|read|
|https://damirscorner.com/blog/posts/20260911-IndexerExtensionMembersInCs15.html|Indexer extension members in C# 15|unknown|2026-09-11|read|
|https://nippysoft.com/en/blog/net-development/dotnet-concurrency-exceptions-cancellation|Concurrency in .NET 10: exceptions, cancellation and limits|Team Nippysoft|2026-11-05|read|
|https://quannguyen.substack.com/p/json-in-net-10-contracts-first-performance|JSON in .NET 10: Contracts First, Performance Second|Quan|2026-06-27|read|
|https://razvanmares.com/blog/c-14-in-practice-cleaner-apis-safer-state-less-ceremony|C# 14 in Practice: Cleaner APIs, Safer State, Less Ceremony|Razvan Mares|unknown|unverified|
|https://anhtu.dev/dotnet-10-memory-gc-optimization-span-arraypool-datas-zero-allocation-patterns-2195|.NET 10 Memory & GC Optimization: Span<T>, ArrayPool, DATAS and Zero-Allocation Patterns|AnhTu.dev|2026-04-26|read|
|https://launchbase.dev/blog/dotnet-10-escape-analysis-stack-allocation|What .NET 10 escape analysis stack-allocates, and what it doesn't|Raphael Lopes|2026-10-29|read| <!-- prose-lint-exempt: article title -->
|https://mertozen.com/en/blog/dotnet-11-aspnet-core-guvenligi-otomatik-csrf-fetch-metadata-dbsc|ASP.NET Core Security in .NET 11: Automatic CSRF Protection with Fetch Metadata, Device Bound Session Credentials and TLS Channel Binding|Mert Özen|2026-11-08|read|
|https://duendesoftware.com/blog/20260901-understanding-dotnet-11-automatic-csrf-protection|Understanding .NET 11 Automatic CSRF Protection: A Guide for Identity Developers|Khalid Abuhakmeh|2026-09-01|read|
|https://startdebugging.net/2026/07/how-to-propagate-a-cancellationtoken-through-async-methods-in-dotnet-11|How to propagate a CancellationToken through async methods in .NET 11|Start Debugging|2026-07-01|read|
|https://devinside.cloud/async-in-dotnet-10-and-11-from-the-inside|Async in .NET 10 and 11 from the Inside: From await to Thread Pool|Marcin Borecki|2026-11-17|read|
|https://csharp-coder.com/2026/07/c-collections-performance-list-vs.html|HashSet vs Dictionary vs List in C#: Measured on .NET 10|CSharp-Coder Lab|2026-07-17|read|
|https://montelli.dev/en/blog/progettare/system-design/02-benchmark-net8|What Does LINQ Actually Cost? Real Benchmarks on .NET 8|Francesco Montelli|2026-02-28|read|
|https://blog.ercanopak.com/c-fix-an-iasyncdisposable-object-whose-disposeasync-never-runs-because-it-was-disposed-synchronously-by-mistake|C#: Fix an IAsyncDisposable Object Whose DisposeAsync Never Runs Because It Was Disposed Synchronously by Mistake|unknown|unknown|unreachable|
|https://devleader.ca/2026/05/03/c-regex-performance-generatedregex-compiled-nonbacktracking-and-timeout|C# Regex Performance: GeneratedRegex, Compiled, NonBacktracking, and Timeout|unknown|2026-07-13|read|
|https://granit-fx.dev/blog/generated-regex-is-not-optional|[GeneratedRegex] Is Not Optional: Compiled Regex Is Dead|JF Meyers|2026-02-21|read|
|https://mertozen.com/en/blog/dotnette-regex-generatedregex-nonbacktracking-timeout-span|Regex in .NET: GeneratedRegex, RegexOptions, Timeouts, NonBacktracking and Span APIs|Mert Özen|2026-11-15|read|
|https://csharp-coder.com/2026/06/c-frozen-collections-high-performance.html|C# FrozenDictionary vs Dictionary: Benchmarks and FrozenSet|CSharp-Coder Lab|2026-06-18|read|
|https://meziantou.net/sync-vs-async-file-i-o-in-dotnet-raw-throughput-scalability-and-buffer-size.htm|Sync vs Async File I/O in .NET: Raw Throughput, Scalability, and Buffer Size|Gérald Barré|2026-11-04|read|
|https://meziantou.net/runtime-async-benchmarks-dotnet-10-vs-dotnet-11.htm|Runtime async benchmarks: .NET 10 vs .NET 11|Gérald Barré|2026-10-30|read|
|https://tutorialshub.ai/tutorials/csharp-channels-with-system-threading-channels/01a27af3-8ee6-7892-b77d-881513be60b9/pitfalls-and-best-practices|Pitfalls and best practices: C# channels with System.Threading.Channels|unknown|unknown|unreachable| <!-- prose-lint-exempt: article title -->
|https://velikececi.com/en/blog/2026-11-19-dotnet-channels-backpressure|Producer-consumer in .NET with Channels: bounded queues and backpressure|Veli Keçeci|2026-11-19|read|
|https://deanamite.dev/json-serialization-performance|Tips: JSON Serialization Performance in .NET|unknown|2026-03-02|read|
|https://tayyabshahid.com/blog/csharp-exception-handling|C# Exceptions: throw vs throw ex and Other Ways to Lose a Stack Trace|Tayyab Shahid|2026-08-25|read|
|https://expona.dev/blog/exception-handling-anti-patterns|Exception handling anti-patterns: a practical .NET guide|Expona Admin|2026-10-27|read|
|https://blog.ndepend.com/csharp-unions|C# 15 Unions|unknown|2026-11-05|read|
|https://jonathas.net/csharp-15-union-types.html|C# 15 Union Types in Practice: Results the Compiler Checks|Jonathas Costa|2026-10-16|read|
|https://daily-devops.net/posts/dotnet-async-evolution-3-runtime-async|Runtime Async in .NET 11: The Runtime Learns to await|Martin Stühmer|2026-11-26|read|
|https://brunovt.be/blog/dotnet-runtime-async|Goodbye MoveNext(): .NET 11 Takes Over Your Awaits|Bruno Van Thournout|2026-10-29|read|
|https://codewithmukesh.com/blog/anti-patterns-to-avoid-dotnet-apis|10 .NET 10 API Anti-Patterns That Break Production (And How to Fix Them)|Mukesh Murugan|2026-05-20|read|
|https://mertozen.com/en/blog/system-text-json-derinlemesine-source-generation-jsonnode-streaming|System.Text.Json in Depth 2: Source Generation, JsonNode/Utf8JsonReader and Streaming Large JSON|Mert Özen|2026-11-14|read|
|https://startdebugging.net/2026/09/how-to-disable-antiforgery-validation-for-a-single-minimal-api-endpoint-in-aspnetcore-11|How to disable antiforgery validation for a single minimal API form endpoint in ASP.NET Core 11|Start Debugging|2026-09-22|read|
|https://raw.githubusercontent.com/EgorBo/BlazingFastDotnet/main/SKILL.md|Blazing Fast .NET Performance|EgorBo|2026-12-25|read|
|https://blog.promptly.mt/dotnet-stream-adapters|.NET 11’s Stream Adapters: Stop Copying Buffers Around|Chris Vella|2026-07-17|read|
|https://steven-giesel.com/blogPost/1fb10ed2-df84-4080-b660-72c04a4cc674|New runtime async is hitting .NET 11, Part 1|unknown|unknown|read|
|https://startdebugging.net/2026/05/dotnet-11-span-based-deflate-gzip-compression|.NET 11 Adds Allocation-Free Deflate and GZip Compression|unknown|2026-05-23|read|
|https://milanjovanovic.tech/blog/csharp-union-types-performance|C# Union Types vs the Result Pattern: Performance|Milan Jovanović|2026-11-21|read|
|https://pyrzyk.net/zstandard-compression-in-dotnet-11|Zstd compression in C# and .NET 11: Zstandard vs GZip|Łukasz Pyrzyk|2026-12-15|read|
|https://npgsqlrest.github.io/blog/benchmarks-2026-11/dotnet.html|.NET 10 and .NET 11: EF Core, Dapper, Plain Npgsql|unknown|unknown|read|
|https://medium.com/@patelrajni31/zstd-is-built-into-net-11-now-i-benchmarked-it-against-brotli-and-gzip-c39c29897644|zstd Is Built Into .NET 11 Now. I Benchmarked It Against Brotli and GZip|Rajni Kavathiya|2026-11-12|read| <!-- prose-lint-exempt: article title -->
|https://dotnet.news/p/the-net-insider-issue-29|The .NET Insider, Issue 29: .NET 11 RC1 & Performance|Levan Jintcharadze|2026-09-22|read|
|https://ivankahl.com/blog/decompiling-the-new-csharp-14-field-keyword|Decompiling the New C# 14 field Keyword|Ivan Kahl|2025-12-17|read|
|https://antondevtips.com/blog/new-features-in-dotnet-10-and-csharp-14|New Features in .NET 10 and C# 14|Anton Martyniuk|2025-11-11|read|
|https://anthonygiretti.com/2026/03/02/net-10-system-text-json-improvements|.NET 10: System.Text.Json Improvements|Anthony Giretti|2026-03-02|read|
|https://professionaldeveloper.net/2026/07/04/c-14-deep-dive|C# 14 Deep Dive|Rodrigo Silva|2026-07-04|read|
|https://the-runtime.dev/articles/escape-analysis-object-stack-allocation-dotnet-10|Escape Analysis in .NET 10: How the JIT Eliminates Heap Allocations Automatically|unknown|2026-05-12|read|
|https://mertozen.com/en/blog/ef-core-10-yenilikleri-named-query-filter-leftjoin-ve-jsonda-complex-type|What's New in EF Core 10: Named Query Filters, LeftJoin and Complex Types in JSON|Mert Özen|2026-11-05|read| <!-- prose-lint-exempt: article title -->
|https://mertozen.com/en/blog/csharp-14-yenilikleri-extension-members-field-ve-null-conditional-atama|What's New in C# 14: Extension Members, field and Null-Conditional Assignment|Mert Özen|2026-11-07|read| <!-- prose-lint-exempt: article title -->
|https://mertozen.com/en/blog/dotnet-6dan-dotnet-10a-io-ve-serializationda-gelenler|What Changed in I/O and Serialization from .NET 6 to .NET 10|Mert Özen|2026-11-14|read|
|https://thomaslevesque.com/2025/04/11/interesting-new-csharp-14-features-coming-with-net-10|unknown|unknown|unknown|unverified|
|https://blog.maartenballiauw.be/posts/2026-10-01-using-aspnet-core-passkeys-for-second-factor-authentication|Using ASP.NET Core Passkeys for Second Factor Authentication|Maarten Balliauw|2026-10-01|read|
|https://anthonygiretti.com/2026/01/19/net-10-post-quantum-cryptography-comes-to-net|.NET 10: Post-Quantum Cryptography Comes to .NET|Anthony Giretti|2026-01-19|read|
|https://strathweb.com/2025/02/ml-kem-and-ml-dsa-post-quantum-cryptography-in-net|ML-KEM and ML-DSA Post-Quantum Cryptography in .NET|Filip W.|2025-02-14|read|
|https://fullstackcity.com/building-ssrf-resistant-http-clients-in-net|Building SSRF-Resistant HTTP Clients in .NET|unknown|unknown|read|
|https://mykolaaleksandrov.dev/posts/2025/11/package-source-mapping|Package Source Mapping in NuGet: hardening mixed public/private feeds|Mykola Aleksandrov|2025-11-23|read|
|https://nestenius.se/net/configuring-asp-net-core-forwarded-headers-middleware|Configuring ASP.NET Core Forwarded Headers Middleware|Tore Nestenius|2025-04-10|read|
|https://blog.danmarshall.dev/articles/secure-csharp-by-design|Secure C# Starts with System Design|Dan Marshall|2026-07-25|read|
|https://blog.ladeak.net/posts/params-readonlyspan|Params ReadOnlySpan|Laszlo|2025-12-28|read|
|https://conradakunga.com/blog/ordered-dictionary-improvements-in-net-9|Ordered Dictionary Improvements In .NET 9|Conrad Akunga|2024-12-05|read|
|https://the-runtime.dev/articles/searchvalues-high-performance-text-searching|SearchValues: The .NET Type That Turns Text Searching Into a SIMD Problem|unknown|2026-04-12|read|
|https://okyrylchuk.dev/blog/whats-new-in-system-text-json-in-dotnet-9|What's New in System.Text.Json in .NET 9|Oleg Kyrylchuk|2024-11-01|read| <!-- prose-lint-exempt: article title -->
|https://steven-giesel.com/blogPost/0594ba85-356b-47f1-89a9-70e9761c582e/three-new-linq-methods-in-net-9|Three New LINQ Methods in .NET 9|Steven Giesel|unknown|read|
|https://amarozka.dev/dotnet9-linq-countby-aggregateby|CountBy & AggregateBy in .NET 9: Cleaner LINQ|amarozka|2025-11-04|read|
|https://blog.ndepend.com/improve-c-code-performance-with-spant|Improve C# Code Performance with Span<T>|unknown|2026-06-01|read|
|https://anthonygiretti.com/2025/03/05/c-13-introducing-system-threading-lock|C# 13: Introducing System.Threading.Lock|Anthony Giretti|2025-03-05|read|
|https://levelup.gitconnected.com/4-hybridcache-gotchas-i-only-found-when-i-tested-my-own-sample-c896e40fc0bc|4 HybridCache Gotchas I Only Found When I Tested My Own Sample|Paul Thomas|2026-10-02|read|
|https://renode.space/blog/dotnet-hosted-service-graceful-shutdown-and-systemd-stop-timeout|Graceful shutdown in .NET: SIGTERM, systemd and Docker|RE:NODE Team|2026-11-13|read|
|https://codingbolt.net/2024/08/03/how-to-use-task-wheneach-in-net-9|How to use Task.WhenEach in .NET 9+|Evangelos Boltsis|2024-08-03|read|
|https://antondevtips.com/blog/how-to-improve-performance-of-my-aspnetcore-web-api-in-18x-times-using-hybridcache-in-dotnet-9|How To Improve Performance Of My ASP.NET Core Web API In 18x Times Using HybridCache In .NET 9|Anton Martyniuk|2024-12-17|read|
|https://remigiuszzalewski.com/blog/ef-core-bulk-operations-executeupdate-executedelete|Insane performance boost in EF core using bulk operations|Remigiusz Zalewski|2024-09-13|read|
|https://the-runtime.dev/articles/system-threading-lock-dedicated-locking|System.Threading.Lock: The Purpose-Built Lock That Replaces Your object Hack|unknown|2026-04-15|read|
|https://nikolatech.net/blogs/improvements-in-dotnet9|Improvements in .NET 9|Nikola Knezevic|2024-11-19|read|
|https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.identity.usermanager-1.addorupdatepasskeyasync|UserManager<TUser>.AddOrUpdatePasskeyAsync Method|Microsoft Learn|unknown|read|
|https://learn.microsoft.com/en-us/dotnet/api/system.collections.generic.ordereddictionary-2.tryadd|OrderedDictionary<TKey,TValue>.TryAdd Method|Microsoft Learn|unknown|read|
|https://learn.microsoft.com/dotnet/core/extensions/options|Options pattern|Microsoft Learn|unknown|read|
|https://github.com/dotnet/runtime/pull/111229|Add Try methods to JsonObject|Flu|2025-01-09|read|
