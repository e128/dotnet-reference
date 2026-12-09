using System;
using System.Threading;
using System.Threading.Tasks;

namespace E128.Reference.Cli;

internal static class Program
{
    internal static async Task<int> Main(string[] args)
    {
        using var cancellation = new CancellationTokenSource();
        Console.CancelKeyPress += (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            cancellation.Cancel();
        };

        return await CliApp.RunAsync(args, cancellation.Token);
    }
}
