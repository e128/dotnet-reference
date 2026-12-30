using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;

namespace E128.Reference.Web;

/// <summary>
///     Reports an unexpected exception to the error sink and then declines to handle it, so the
///     exception handler middleware still writes the problem response.
/// </summary>
internal sealed class UnexpectedExceptionHandler(IUnexpectedErrorSink sink) : IExceptionHandler
{
    public ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        sink.Report(httpContext, exception);
        return ValueTask.FromResult(false);
    }
}
