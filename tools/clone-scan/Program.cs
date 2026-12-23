#!/usr/bin/env dotnet
#:property PublishAot=false
#:package Microsoft.CodeAnalysis.Common
#:package Microsoft.CodeAnalysis.CSharp
#:include CloneMember.cs
#:include CloneReport.cs
#:include CloneScanner.cs
#:include CloneBaseline.cs
#:include CloneSelfTests.cs

using System;
using System.IO;
using System.Threading;
using CloneScan;

const string usage = """
    usage: clone-scan --check [--root DIR]    fail on a clone group the baseline does not hold
           clone-scan --list [--root DIR]     print every clone group
           clone-scan --update [--root DIR]   shrink the baseline to the groups that remain
           clone-scan --init [--root DIR]     write the first baseline; refused when one exists
           clone-scan --self-test             run the seeded detection cases

    """;

var mode = args.Length > 0 ? args[0] : string.Empty;
var root = args.Length > 2 && string.Equals(args[1], "--root", StringComparison.Ordinal)
    ? args[2]
    : Directory.GetCurrentDirectory();

var report = mode switch
{
    "--self-test" => CloneSelfTests.Run(),
    "--check" or "--list" or "--update" or "--init" => await CloneBaseline.RunAsync(mode, root, CancellationToken.None).ConfigureAwait(false),
    _ => new CloneReport(2, string.Empty, usage)
};

await Console.Out.WriteAsync(report.Output.AsMemory(), CancellationToken.None).ConfigureAwait(false);
await Console.Error.WriteAsync(report.Error.AsMemory(), CancellationToken.None).ConfigureAwait(false);
return report.ExitCode;
