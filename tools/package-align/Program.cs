#!/usr/bin/env dotnet
#:property PublishAot=false
#:include ToolOptions.cs
#:include ToolResult.cs
#:include PropsLocator.cs
#:include PackageVersionEntry.cs
#:include ../../src/E128.Analyzers/Reliability/CorePackageTrain.cs
#:include PropsDocument.cs
#:include DriftKind.cs
#:include AlignmentFinding.cs
#:include PackageChange.cs
#:include FileReport.cs
#:include AlignmentFinder.cs
#:include ReportRenderer.cs
#:include SelfTests.cs
#:include App.cs

using System;
using System.Threading;
using PackageAlign;

var result = await App.RunAsync(args).ConfigureAwait(false);
if (result.Output.Length > 0)
{
    await Console.Out.WriteAsync(result.Output.AsMemory(), CancellationToken.None).ConfigureAwait(false);
}

if (result.Error.Length > 0)
{
    await Console.Error.WriteAsync(result.Error.AsMemory(), CancellationToken.None).ConfigureAwait(false);
}

return result.ExitCode;
