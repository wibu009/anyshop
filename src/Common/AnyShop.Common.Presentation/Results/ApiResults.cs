using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Domain.Results;
using Microsoft.AspNetCore.Http;

namespace AnyShop.Common.Presentation.Results;

public static class ApiResults
{
    public static IResult ToOk<T>(this Result<T> result) =>
        result.IsSuccess ? TypedResults.Ok(result.Value) : Problem(result.Error);

    public static IResult ToNoContent<T>(this Result<T> result) => result.IsSuccess ? TypedResults.NoContent() : Problem(result.Error);

    public static IResult ToCreated<T>(this Result<T> result, Func<T, string> uri) =>
        result.IsSuccess ? TypedResults.Created(uri(result.Value), result.Value) : Problem(result.Error);

    /// <summary>
    /// Answers a command that can be repeated: 201 the first time and 200 after that, both with the saved record.
    /// </summary>
    public static async Task<IResult> ToSavedAsync<T>(this Result<SaveOutcome> result, Func<Task<Result<T>>> read, string uri)
    {
        if (!result.IsSuccess)
        {
            return Problem(result.Error);
        }

        var saved = await read();
        return result.Value == SaveOutcome.Created ? saved.ToCreated(_ => uri) : saved.ToOk();
    }

    public static IResult Problem(Error error)
    {
        var status = error.Type switch
        {
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            ErrorType.Invalid => StatusCodes.Status400BadRequest,
            _ => StatusCodes.Status409Conflict,
        };
        return Problem(status, error.Code, error.Message, error.Fields);
    }

    public static IResult Problem(
        int status, string code, string message, IReadOnlyDictionary<string, string>? fields = null)
    {
        var extensions = new Dictionary<string, object?> { ["code"] = code };
        if (fields is { Count: > 0 })
        {
            extensions["errors"] = fields;
        }

        return TypedResults.Problem(title: message, statusCode: status, extensions: extensions);
    }
}
