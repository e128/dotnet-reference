using System.Threading.Tasks;
using E128.Analyzers.Design;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ConsoleDirectUseE128AnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task ConsoleWriteLine_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<ConsoleDirectUseAnalyzer>("""
                           using System;

                           class C
                           {
                               void M()
                               {
                                   {|E128045:Console.WriteLine|}("hello");
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ConsoleReadLine_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<ConsoleDirectUseAnalyzer>("""
                           using System;

                           class C
                           {
                               void M()
                               {
                                   var line = {|E128045:Console.ReadLine|}();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ConsoleError_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<ConsoleDirectUseAnalyzer>("""
                           using System;

                           class C
                           {
                               void M()
                               {
                                   var err = {|E128045:Console.Error|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ProgramClass_NoDiagnostic()
    {
        return AnalyzerTestRunner.VerifyAsync<ConsoleDirectUseAnalyzer>("""
                           using System;

                           class Program
                           {
                               static void Main()
                               {
                                   Console.WriteLine("hello");
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TerminalAdapter_NoDiagnostic()
    {
        return AnalyzerTestRunner.VerifyAsync<ConsoleDirectUseAnalyzer>("""
                           using System;

                           namespace Example.Rendering
                           {
                               public interface ITerminalPrompt { }
                           }

                           class Terminal : Example.Rendering.ITerminalPrompt
                           {
                               public void M()
                               {
                                   Console.WriteLine("hello");
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TerminalAdapter_InAConsumerNamespace_NoDiagnostic()
    {
        return AnalyzerTestRunner.VerifyAsync<ConsoleDirectUseAnalyzer>("""
                           using System;

                           namespace Consumer.App.Terminal
                           {
                               public interface ITerminalPrompt { }
                           }

                           class Terminal : Consumer.App.Terminal.ITerminalPrompt
                           {
                               public string M()
                               {
                                   return Console.ReadLine() ?? "";
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TerminalWriterAdapter_InAConsumerNamespace_NoDiagnostic()
    {
        return AnalyzerTestRunner.VerifyAsync<ConsoleDirectUseAnalyzer>("""
                           using System;

                           namespace Consumer.Cli
                           {
                               public interface ITerminalWriter { }
                           }

                           class Terminal : Consumer.Cli.ITerminalWriter
                           {
                               public void M()
                               {
                                   Console.WriteLine("hello");
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NonConsoleWriteLine_NoDiagnostic()
    {
        return AnalyzerTestRunner.VerifyAsync<ConsoleDirectUseAnalyzer>("""
                           using System.Diagnostics;

                           class C
                           {
                               void M()
                               {
                                   Debug.WriteLine("hello");
                               }
                           }
                           """);
    }
}
