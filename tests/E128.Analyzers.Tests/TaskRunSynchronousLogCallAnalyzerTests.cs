using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class TaskRunSynchronousLogCallAnalyzerTests
{
    private static readonly ReferenceAssemblies Net100WithLogging = ReferenceAssemblies.Net.Net100
        .AddPackages([new PackageIdentity("Microsoft.Extensions.Logging.Abstractions", "10.0.13")]);

    private static AnalyzerTestOptions Options => new() { References = Net100WithLogging };

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnAwaitedTaskRunWrapsAnExtensionLogCall()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskRunSynchronousLogCallAnalyzer>("""
                                                                                 using System;
                                                                                 using System.Threading.Tasks;
                                                                                 using Microsoft.Extensions.Logging;

                                                                                 class C
                                                                                 {
                                                                                     private readonly ILogger _logger = null!;

                                                                                     async Task<bool> DoesTenantExist(Guid id)
                                                                                     {
                                                                                         await {|E128387:Task.Run(() => _logger.LogInformation("Tenant {Id} exists", id))|};
                                                                                         return id != Guid.Empty;
                                                                                     }
                                                                                 }
                                                                                 """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheLogMethodCarriesLoggerMessage()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskRunSynchronousLogCallAnalyzer>("""
                                                                                 using System;
                                                                                 using System.Threading.Tasks;
                                                                                 using Microsoft.Extensions.Logging;

                                                                                 static class Log
                                                                                 {
                                                                                     [LoggerMessage(Level = LogLevel.Information, Message = "Tenant {TenantSecondaryId} exists")]
                                                                                     public static void LogTenantExists(this ILogger logger, Guid tenantSecondaryId) { }
                                                                                 }

                                                                                 class C
                                                                                 {
                                                                                     private readonly ILogger _logger = null!;

                                                                                     async Task<bool> DoesTenantExist(Guid id)
                                                                                     {
                                                                                         await {|E128387:Task.Run(() => _logger.LogTenantExists(id))|};
                                                                                         return id != Guid.Empty;
                                                                                     }
                                                                                 }
                                                                                 """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheLogMethodIsStaticWithLoggerMessage()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskRunSynchronousLogCallAnalyzer>("""
                                                                                 using System;
                                                                                 using System.Threading.Tasks;
                                                                                 using Microsoft.Extensions.Logging;

                                                                                 static class Log
                                                                                 {
                                                                                     [LoggerMessage(Level = LogLevel.Information, Message = "Tenant {TenantSecondaryId} exists")]
                                                                                     public static void LogTenantExists(ILogger logger, Guid tenantSecondaryId) { }
                                                                                 }

                                                                                 class C
                                                                                 {
                                                                                     private readonly ILogger _logger = null!;

                                                                                     async Task M(Guid id)
                                                                                     {
                                                                                         await {|E128387:Task.Run(() => Log.LogTenantExists(_logger, id))|};
                                                                                     }
                                                                                 }
                                                                                 """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForBeginScopeAndEmptyLambda()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskRunSynchronousLogCallAnalyzer>("""
                                                                                 using System.Threading.Tasks;
                                                                                 using Microsoft.Extensions.Logging;

                                                                                 class C
                                                                                 {
                                                                                     private readonly ILogger _logger = null!;

                                                                                     async Task M()
                                                                                     {
                                                                                         await Task.Run(() => _logger.BeginScope("scope"));
                                                                                         await Task.Run(() => { });
                                                                                     }
                                                                                 }
                                                                                 """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenBlockBodyAndConfigureAwaitWrapOneLogCall()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskRunSynchronousLogCallAnalyzer>("""
                                                                                 using System.Threading.Tasks;
                                                                                 using Microsoft.Extensions.Logging;

                                                                                 class C
                                                                                 {
                                                                                     private readonly ILogger _logger = null!;

                                                                                     async Task M()
                                                                                     {
                                                                                         await {|E128387:Task.Run(() =>
                                                                                         {
                                                                                             _logger.LogWarning("slow");
                                                                                         })|};
                                                                                         await {|E128387:Task.Run(delegate { _logger.Log(LogLevel.Debug, "x"); })|};
                                                                                         await {|E128387:Task.Run(() => _logger.LogError("x"))|}.ConfigureAwait(false);
                                                                                     }
                                                                                 }
                                                                                 """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForCpuBoundWorkAndExtraStatements()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskRunSynchronousLogCallAnalyzer>("""
                                                                                 using System.Threading.Tasks;
                                                                                 using Microsoft.Extensions.Logging;

                                                                                 class C
                                                                                 {
                                                                                     private readonly ILogger _logger = null!;

                                                                                     static int HashLargeFile(string path) => path.Length;
                                                                                     static void Work() { }
                                                                                     static int Compute() => 1;

                                                                                     async Task M(string path)
                                                                                     {
                                                                                         await Task.Run(() => HashLargeFile(path));
                                                                                         await Task.Run(() => { HashLargeFile(path); });
                                                                                         await Task.Run(() =>
                                                                                         {
                                                                                             _logger.LogInformation("start");
                                                                                             Work();
                                                                                         });
                                                                                         await Task.Run(() => _logger.LogInformation("{Value}", Compute()));
                                                                                     }
                                                                                 }
                                                                                 """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheTaskIsStoredReturnedOrPassedOn()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskRunSynchronousLogCallAnalyzer>("""
                                                                                 using System.Threading.Tasks;
                                                                                 using Microsoft.Extensions.Logging;

                                                                                 class C
                                                                                 {
                                                                                     private readonly ILogger _logger = null!;

                                                                                     Task M()
                                                                                     {
                                                                                         var stored = Task.Run(() => _logger.LogInformation("x"));
                                                                                         Task.Run(() => _logger.LogInformation("y"));
                                                                                         return Task.Run(() => _logger.LogInformation("z"));
                                                                                     }
                                                                                 }
                                                                                 """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForAsyncLambdasAndMethodGroups()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskRunSynchronousLogCallAnalyzer>("""
                                                                                 using System.Threading.Tasks;
                                                                                 using Microsoft.Extensions.Logging;

                                                                                 class C
                                                                                 {
                                                                                     private readonly ILogger _logger = null!;

                                                                                     void Write() => _logger.LogInformation("x");

                                                                                     async Task M()
                                                                                     {
                                                                                         await Task.Run(async () =>
                                                                                         {
                                                                                             _logger.LogInformation("x");
                                                                                             await Task.Yield();
                                                                                         });
                                                                                         await Task.Run(Write);
                                                                                     }
                                                                                 }
                                                                                 """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTaskRunPassesCancellationToken()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskRunSynchronousLogCallAnalyzer>("""
                                                                                 using System;
                                                                                 using System.Threading;
                                                                                 using System.Threading.Tasks;
                                                                                 using Microsoft.Extensions.Logging;

                                                                                 class C
                                                                                 {
                                                                                     private readonly ILogger _logger = null!;

                                                                                     async Task M()
                                                                                     {
                                                                                         await Task.Run(() => _logger.LogInformation("x"), CancellationToken.None);
                                                                                     }
                                                                                 }
                                                                                 """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForACustomWrapperAndProjectLookalikeRun()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskRunSynchronousLogCallAnalyzer>("""
                                                                                 using System;
                                                                                 using System.Threading.Tasks;
                                                                                 using Microsoft.Extensions.Logging;

                                                                                 class Audit
                                                                                 {
                                                                                     public void LogEvent(string message) { }
                                                                                 }

                                                                                 static class Runner
                                                                                 {
                                                                                     public static Task Run(Action work) { work(); return Task.CompletedTask; }
                                                                                 }

                                                                                 class C
                                                                                 {
                                                                                     private readonly Audit _audit = new();
                                                                                     private readonly ILogger _logger = null!;

                                                                                     async Task M()
                                                                                     {
                                                                                         await Task.Run(() => _audit.LogEvent("x"));
                                                                                         await Runner.Run(() => _logger.LogInformation("x"));
                                                                                     }
                                                                                 }
                                                                                 """, options: Options);
    }
}
