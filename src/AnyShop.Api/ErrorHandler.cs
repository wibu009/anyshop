using System.Text.Json;
using AnyShop.Shared;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace AnyShop.Api;

/// <summary>Turns exceptions into problem responses with a message a person can act on.</summary>
internal sealed class ErrorHandler(IProblemDetailsService problems, ILogger<ErrorHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var problem = exception switch
        {
            RuleException e => Problem(e.Status, e.Code, e.Message),
            InvalidInputException e => Problem(StatusCodes.Status400BadRequest, "invalid_input", e.Message, e.Errors),
            BadHttpRequestException { InnerException: JsonException } => Problem(
                StatusCodes.Status400BadRequest, "invalid_input", "A field has a value of the wrong kind."),
            BadHttpRequestException e => Problem(e.StatusCode, "invalid_request", "The request could not be read."),
            _ => Problem(StatusCodes.Status500InternalServerError, "unexpected",
                "Something went wrong on the server. Nothing was saved unless you see it in the lists."),
        };

        // ASP.NET Core does not log an exception that a handler has answered.
        if (problem.Status == StatusCodes.Status500InternalServerError && !context.RequestAborted.IsCancellationRequested)
        {
            logger.LogError(exception, "Unexpected error in {Method} {Path}", context.Request.Method, context.Request.Path);
        }

        context.Response.StatusCode = problem.Status!.Value;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context, ProblemDetails = problem, Exception = exception,
        });
    }

    private static ProblemDetails Problem(
        int status, string code, string title, IReadOnlyDictionary<string, string>? errors = null)
    {
        var problem = new ProblemDetails { Status = status, Title = title };
        problem.Extensions["code"] = code;
        if (errors is not null)
        {
            problem.Extensions["errors"] = errors;
        }

        return problem;
    }
}
