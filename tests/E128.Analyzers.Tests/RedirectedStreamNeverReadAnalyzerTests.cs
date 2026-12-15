using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RedirectedStreamNeverReadAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_RedirectedOutputNeverRead()
    {
        return AnalyzerTestRunner.VerifyAsync<RedirectedStreamNeverReadAnalyzer>("""
                           using System.Diagnostics;
                           class C
                           {
                               void M()
                               {
                                   var process = new Process();
                                   process.StartInfo.FileName = "tool";
                                   process.StartInfo.RedirectStandardOutput = true;
                                   {|E128366:process.Start()|};
                                   process.WaitForExit(1000);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_RedirectedErrorInInitializerNeverRead()
    {
        return AnalyzerTestRunner.VerifyAsync<RedirectedStreamNeverReadAnalyzer>("""
                           using System.Diagnostics;
                           class C
                           {
                               void M()
                               {
                                   var process = new Process
                                   {
                                       StartInfo = new ProcessStartInfo("tool") { RedirectStandardError = true }
                                   };
                                   {|E128366:process.Start()|};
                                   process.WaitForExit(1000);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenOnlyOneRedirectedStreamIsRead()
    {
        return AnalyzerTestRunner.VerifyAsync<RedirectedStreamNeverReadAnalyzer>("""
                           using System.Diagnostics;
                           class C
                           {
                               string M()
                               {
                                   var process = new Process();
                                   process.StartInfo.RedirectStandardOutput = true;
                                   process.StartInfo.RedirectStandardError = true;
                                   {|E128366:process.Start()|};
                                   return process.StandardOutput.ReadToEnd();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_BothRedirectedStreamsAreRead()
    {
        return AnalyzerTestRunner.VerifyAsync<RedirectedStreamNeverReadAnalyzer>("""
                           using System.Diagnostics;
                           class C
                           {
                               void M()
                               {
                                   var process = new Process();
                                   process.StartInfo.RedirectStandardOutput = true;
                                   process.StartInfo.RedirectStandardError = true;
                                   process.Start();
                                   process.BeginOutputReadLine();
                                   process.BeginErrorReadLine();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_RedirectedOutputIsRead()
    {
        return AnalyzerTestRunner.VerifyAsync<RedirectedStreamNeverReadAnalyzer>("""
                           using System.Diagnostics;
                           class C
                           {
                               string M()
                               {
                                   var process = new Process();
                                   process.StartInfo.RedirectStandardOutput = true;
                                   process.Start();
                                   return process.StandardOutput.ReadToEnd();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_NoRedirect()
    {
        return AnalyzerTestRunner.VerifyAsync<RedirectedStreamNeverReadAnalyzer>("""
                           using System.Diagnostics;
                           class C
                           {
                               void M()
                               {
                                   var process = new Process();
                                   process.StartInfo.RedirectStandardOutput = false;
                                   process.Start();
                                   process.WaitForExit(1000);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_StartInfoFromParameter()
    {
        return AnalyzerTestRunner.VerifyAsync<RedirectedStreamNeverReadAnalyzer>("""
                           using System.Diagnostics;
                           class C
                           {
                               void M(ProcessStartInfo startInfo)
                               {
                                   var process = new Process { StartInfo = startInfo };
                                   process.Start();
                                   process.WaitForExit(1000);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_UseShellExecute()
    {
        return AnalyzerTestRunner.VerifyAsync<RedirectedStreamNeverReadAnalyzer>("""
                           using System.Diagnostics;
                           class C
                           {
                               void M()
                               {
                                   var process = new Process();
                                   process.StartInfo.UseShellExecute = true;
                                   process.StartInfo.RedirectStandardOutput = true;
                                   process.Start();
                                   process.WaitForExit(1000);
                               }
                           }
                           """);
    }
}
