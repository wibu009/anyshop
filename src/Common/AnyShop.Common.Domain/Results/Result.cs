using System.Diagnostics.CodeAnalysis;

namespace AnyShop.Common.Domain.Results;

/// <summary>The outcome of an operation that a business rule can refuse.</summary>
public class Result
{
    protected Result(Error? error) => Error = error;

    public Error? Error { get; }

    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsSuccess => Error is null;

    public static Result Success { get; } = new(null);

    public static Result<T> From<T>(T value) => new(value);

    public static implicit operator Result(Error error) => new(error);
}
