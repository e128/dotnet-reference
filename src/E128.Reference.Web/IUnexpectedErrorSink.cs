using System;
using Microsoft.AspNetCore.Http;

namespace E128.Reference.Web;

/// <summary>
///     Receives each unexpected exception the web host turns into a problem response. Replace the
///     registration to send these errors elsewhere. Routine requests never reach the sink.
/// </summary>
internal interface IUnexpectedErrorSink
{
    void Report(HttpContext context, Exception exception);
}
