using System;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace E128.Reference.Web;

/// <summary>
///     The default error sink. It writes one error event per unexpected exception through a keyed
///     logger factory that is separate from the host logging pipeline. The host pipeline keeps no
///     providers, so routine requests stay quiet and pay no per-request logging cost.
/// </summary>
internal sealed partial class LoggerErrorSink([FromKeyedServices(nameof(IUnexpectedErrorSink))] ILoggerFactory factory) : IUnexpectedErrorSink
{
    internal const string CategoryName = "E128.Reference.Web.UnexpectedErrors";

    public void Report(HttpContext context, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(exception);

        LogUnhandledException(factory.CreateLogger(CategoryName), exception, context.Request.Method, context.Request.Path.Value ?? string.Empty);
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Error, Message = "Unhandled exception on {Method} {Path}")]
    private static partial void LogUnhandledException(ILogger logger, Exception exception, string method, string path);
}
