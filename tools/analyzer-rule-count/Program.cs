#!/usr/bin/env dotnet
#:property PublishAot=false
#:package Microsoft.CodeAnalysis.Common
#:package Microsoft.CodeAnalysis.CSharp
#:package Microsoft.CodeAnalysis.CSharp.Workspaces
#:package Microsoft.Bcl.AsyncInterfaces
#:include ToolOptions.cs
#:include ParseState.cs
#:include PackagePin.cs
#:include SeverityPolicy.cs
#:include PackageRuleCount.cs
#:include DescriptorInfo.cs
#:include PackageInspector.cs
#:include RuleCountBuilder.cs
#:include ReleaseAudit.cs
#:include ReportRenderer.cs
#:include SnapshotDocument.cs
#:include SelfTests.cs
#:include ../shared/BoundedHttpContentReader.cs

using System;
using System.Threading;
using System.Threading.Tasks;
using E128.Tools;

const int usageExitCode = 2;

ToolOptions options;
try
{
    options = ToolOptions.Parse(args);
}
catch (ArgumentException exception)
{
    await Console.Error.WriteLineAsync(exception.Message.AsMemory(), CancellationToken.None);
    return usageExitCode;
}

if (options.ShowHelp)
{
    await Console.Out.WriteLineAsync(ToolOptions.HelpText.AsMemory(), CancellationToken.None);
    return 0;
}

if (options.SelfTest)
{
    return await RunSelfTestAsync();
}

try
{
    if (options.Release)
    {
        var descriptors = ReleaseAudit.Read(options.Root);
        await Console.Out.WriteLineAsync(ReleaseAudit.RenderJson(descriptors).AsMemory(), CancellationToken.None);
        return 0;
    }

    var builder = new RuleCountBuilder(options.Root);
    var counts = await builder.BuildAsync();
    var output = options.Json ? ReportRenderer.RenderJson(counts) : ReportRenderer.RenderMarkdown(counts);

    if (options.Write)
    {
        await SnapshotDocument.WriteAsync(options.Root, output, options.Timestamp);
        await Console.Out.WriteLineAsync(
            "Updated lode/dotnet/analyzers/rule-counts.md".AsMemory(), CancellationToken.None);
        return 0;
    }

    if (options.Check)
    {
        var silent = RuleCountBuilder.SilentOffRules(counts);
        if (silent.Count > 0)
        {
            await Console.Error.WriteLineAsync(
                ("An off-by-default rule resolves to off. Add dotnet_diagnostic.<ID>.severity = error, or = none with a reason:"
                    + Environment.NewLine
                    + string.Join(Environment.NewLine, silent)).AsMemory(),
                CancellationToken.None);
            return 1;
        }

        if (await SnapshotDocument.IsCurrentAsync(options.Root, output))
        {
            await Console.Out.WriteLineAsync("Rule-count snapshot is current".AsMemory(), CancellationToken.None);
            return 0;
        }

        await Console.Error.WriteLineAsync(
            "Rule-count snapshot is stale. Run scripts/rule-count.sh --write".AsMemory(), CancellationToken.None);
        return 1;
    }

    await Console.Out.WriteLineAsync(output.AsMemory(), CancellationToken.None);
    return 0;
}
catch (InvalidOperationException exception)
{
    await Console.Error.WriteLineAsync(exception.Message.AsMemory(), CancellationToken.None);
    return 1;
}

static async Task<int> RunSelfTestAsync()
{
    var failures = await SelfTests.RunAsync();
    foreach (var failure in failures)
    {
        await Console.Error.WriteLineAsync(failure.AsMemory(), CancellationToken.None);
    }

    await Console.Out.WriteLineAsync(
        (failures.Count is 0 ? "ok self-test" : "self-test failed").AsMemory(), CancellationToken.None);
    return failures.Count is 0 ? 0 : 1;
}
