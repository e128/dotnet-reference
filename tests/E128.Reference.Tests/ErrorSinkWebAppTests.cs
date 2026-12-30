using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using E128.Reference.Core.Models;
using E128.Reference.Core.Services;
using E128.Reference.Web;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Xunit;

namespace E128.Reference.Tests;

/// <summary>
///     The web host keeps routine requests quiet and provider-free, but an unexpected exception must
///     reach the error sink, so an operator sees more than a problem response.
/// </summary>
public sealed class ErrorSinkWebAppTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    [Trait("Category", "CI")]
    public async Task UnexpectedException_ReturnsProblemAndReportsOneErrorEvent()
    {
        var sink = new RecordingErrorSink();
        await using var host = CreateFactory(sink, static services =>
        {
            _ = services.RemoveAll<IGreetingService>();
            _ = services.AddSingleton<IGreetingService>(new ThrowingGreetingService());
        });
        using var client = host.CreateClient();

        using var response = await client.PostAsJsonAsync("/greetings", new GreetingRequest("Ada"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var report = Assert.Single(sink.Reports);
        var exception = Assert.IsType<InvalidOperationException>(report.Exception);
        Assert.Equal(ThrowingGreetingService.FailureMessage, exception.Message);
        Assert.Equal("/greetings", report.RequestRoute);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task RoutineRequests_ReportNothingAndRegisterNoLoggingProvider()
    {
        var sink = new RecordingErrorSink();
        await using var host = CreateFactory(sink, static _ => { });
        using var client = host.CreateClient();

        using var root = await client.GetAsync(new Uri("/", UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, TestContext.Current.CancellationToken);
        using var created = await client.PostAsJsonAsync("/greetings", new GreetingRequest("Ada"), TestContext.Current.CancellationToken);
        using var blank = await client.PostAsJsonAsync("/greetings", new GreetingRequest(" "), TestContext.Current.CancellationToken);
        using var recent = await client.GetAsync(new Uri("/greetings?count=1", UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, TestContext.Current.CancellationToken);
        using var invalid = await client.GetAsync(new Uri("/greetings?count=0", UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, TestContext.Current.CancellationToken);
        using var missing = await client.GetAsync(new Uri("/missing", UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, root.StatusCode);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
        Assert.Equal(HttpStatusCode.OK, recent.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Empty(sink.Reports);
        Assert.Empty(host.Services.GetServices<ILoggerProvider>());
    }

    [Fact]
    [Trait("Category", "CI")]
    public void LoggerErrorSink_WritesOneErrorEventNamingTheRequestAndTheException()
    {
        using var recorder = new RecordingLoggerProvider();
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.Path = "/greetings";
        var failure = new InvalidOperationException("boom");

        using var loggerFactory = LoggerFactory.Create(logging => logging.AddProvider(recorder));
        new LoggerErrorSink(loggerFactory).Report(context, failure);

        var entry = Assert.Single(recorder.Entries);
        Assert.Equal(LoggerErrorSink.CategoryName, entry.Category);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Same(failure, entry.Exception);
        Assert.Equal("Unhandled exception on POST /greetings", entry.Message);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void LoggerErrorSink_ReportsAnExceptionWithoutARequestPath()
    {
        using var recorder = new RecordingLoggerProvider();
        using var loggerFactory = LoggerFactory.Create(logging => logging.AddProvider(recorder));
        var features = new FeatureCollection();
        features.Set<IHttpRequestFeature>(new HttpRequestFeature { Method = HttpMethods.Get, Path = null! });
        var context = new DefaultHttpContext(features);
        var failure = new InvalidOperationException("boom");

        new LoggerErrorSink(loggerFactory).Report(context, failure);

        var entry = Assert.Single(recorder.Entries);
        Assert.Same(failure, entry.Exception);
        Assert.Equal("Unhandled exception on GET ", entry.Message);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void DefaultRegistration_ResolvesTheLoggerErrorSink()
    {
        using var provider = new ServiceCollection().AddReferenceWebServices().BuildServiceProvider();

        _ = Assert.IsType<LoggerErrorSink>(provider.GetRequiredService<IUnexpectedErrorSink>());
    }

    private WebApplicationFactory<Program> CreateFactory(RecordingErrorSink sink, Action<IServiceCollection> configure)
    {
        return factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                _ = services.RemoveAll<IUnexpectedErrorSink>();
                _ = services.AddSingleton<IUnexpectedErrorSink>(sink);
                configure(services);
            }));
    }

    private sealed record ErrorReport(string RequestRoute, Exception Exception);

    private sealed record LogEntry(string Category, LogLevel Level, string Message, Exception? Exception);

    private sealed class RecordingErrorSink : IUnexpectedErrorSink
    {
        private readonly ConcurrentQueue<ErrorReport> _reports = new();

        internal ErrorReport[] Reports => [.. _reports];

        public void Report(HttpContext context, Exception exception)
        {
            _reports.Enqueue(new ErrorReport(context.Request.Path.Value ?? string.Empty, exception));
        }
    }

    private sealed class RecordingLoggerProvider : ILoggerProvider
    {
        private readonly ConcurrentQueue<LogEntry> _entries = new();

        internal LogEntry[] Entries => [.. _entries];

        public ILogger CreateLogger(string categoryName)
        {
            return new CategoryLogger(categoryName, _entries);
        }

        public void Dispose()
        {
        }
    }

    private sealed class CategoryLogger(string category, ConcurrentQueue<LogEntry> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            _ = state;
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return logLevel is not LogLevel.None;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            ArgumentNullException.ThrowIfNull(formatter);
            _ = eventId;
            entries.Enqueue(new LogEntry(category, logLevel, formatter(state, exception), exception));
        }
    }

    private sealed class ThrowingGreetingService : IGreetingService
    {
        internal const string FailureMessage = "The greeting service failed on purpose.";

        public Task<GreetingResult> GreetAsync(GreetingRequest request, CancellationToken cancellationToken)
        {
            _ = request;
            _ = cancellationToken;
            return Task.FromException<GreetingResult>(new InvalidOperationException(FailureMessage));
        }
    }
}
