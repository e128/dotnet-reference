using System;
using System.Threading;
using E128.Reference.Cli;

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};

return await CliApp.CreateRootCommand().Parse(args).InvokeAsync(cancellationToken: cancellation.Token);
