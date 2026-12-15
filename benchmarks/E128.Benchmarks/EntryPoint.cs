using System;
using System.IO;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;

namespace E128.Benchmarks;

/// <summary>
///     Starter benchmarks. A human must review them before anyone trusts a number.
///     Run in Release, ideally in a Linux container:
///     <c lang="bash">dotnet run -c Release --project benchmarks/E128.Benchmarks -- --filter '*'</c>.
///     The in-process toolchain keeps BenchmarkDotNet from building a generated project inside this repository tree.
///     The process starts in the output folder. WebApplicationFactory reads MvcTestingAppManifest.json from the
///     current folder, and BenchmarkDotNet writes its default artifacts there, inside the ignored artifacts tree.
///     The change also makes a relative path in a command-line argument resolve against the output folder.
///     Pass <c lang="bash">--gate</c> to run the short job used by the performance gate.
/// </summary>
internal static class EntryPoint
{
    private const string GateFlag = "--gate";

    private static void Main(string[] args)
    {
        Directory.SetCurrentDirectory(AppContext.BaseDirectory);

        var gate = Array.Exists(args, static argument => string.Equals(argument, GateFlag, StringComparison.Ordinal));
        var runArgs = gate
            ? Array.FindAll(args, static argument => !string.Equals(argument, GateFlag, StringComparison.Ordinal))
            : args;
        var job = gate
            ? Job.ShortRun.WithInvocationCount(32).WithWarmupCount(8)
            : Job.Default;
        var config = DefaultConfig.Instance
            .AddJob(job.WithToolchain(InProcessEmitToolchain.Instance));

        _ = BenchmarkSwitcher.FromAssembly(typeof(EntryPoint).Assembly).Run(runArgs, config);
    }
}
