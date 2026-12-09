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

using System;
using System.Threading;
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
