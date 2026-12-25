using System.Text.Json;
using AnyShop.Common.Presentation.Results;
using Microsoft.AspNetCore.Diagnostics;

namespace AnyShop.Api.Middleware;

/// <summary>
/// Answers what the application did not expect: bugs and unreadable requests. Refusals by business rules are
/// results, not exceptions, and never come here.
/// </summary>
internal sealed class ErrorHandler(ILogger<ErrorHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var problem = exception switch
        {
            BadHttpRequestException { InnerException: JsonException } => ApiResults.Problem(
                StatusCodes.Status400BadRequest, "invalid_input", "A field has a value of the wrong kind. Write numbers without a sign for thousands, such as 1500 or 0.35."),
            BadHttpRequestException e => ApiResults.Problem(e.StatusCode, "invalid_request", "The request could not be read."),
            _ => ApiResults.Problem(StatusCodes.Status500InternalServerError, "unexpected",
                "Something went wrong on the server. Nothing was saved unless you see it in the lists."),
        };

        // ASP.NET Core does not log an exception that a handler has answered.
        if (exception is not BadHttpRequestException && !context.RequestAborted.IsCancellationRequested)
        {
            logger.LogError(exception, "Unexpected error in {Method} {Path}", context.Request.Method, context.Request.Path);
        }

        await problem.ExecuteAsync(context);
        return true;
    }
}
