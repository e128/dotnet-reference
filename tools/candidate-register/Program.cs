#!/usr/bin/env dotnet
#:property PublishAot=false
#:include CommandKind.cs
#:include ToolResult.cs
#:include AddValues.cs
#:include AddFlags.cs
#:include AddParseState.cs
#:include ToolOptions.cs
#:include RegisterEntry.cs
#:include AddOutcome.cs
#:include LedgerBlock.cs
#:include TextFile.cs
#:include RegisterFiles.cs
#:include RegisterWriter.cs
#:include ReportWriter.cs
#:include SelfTests.cs
#:include App.cs

using System;
using System.Threading;
using CandidateRegister;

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
