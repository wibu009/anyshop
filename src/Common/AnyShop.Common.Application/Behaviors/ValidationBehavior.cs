using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Common.Application.Behaviors;

internal static class ValidationBehavior
{
    private static Error? Check<TRequest>(IValidator<TRequest> validator, TRequest request)
    {
        var checks = new InputChecks();
        validator.Validate(request, checks);
        return checks.Error;
    }

    internal sealed class Command<TCommand, TResponse>(
        ICommandHandler<TCommand, TResponse> inner, IValidator<TCommand> validator) : ICommandHandler<TCommand, TResponse>
        where TCommand : ICommand<TResponse>
    {
        public async Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken ct) =>
            Check(validator, command) is { } error ? error : await inner.HandleAsync(command, ct);
    }

    internal sealed class Query<TQuery, TResponse>(
        IQueryHandler<TQuery, TResponse> inner, IValidator<TQuery> validator) : IQueryHandler<TQuery, TResponse>
        where TQuery : IQuery<TResponse>
    {
        public async Task<Result<TResponse>> HandleAsync(TQuery query, CancellationToken ct) =>
            Check(validator, query) is { } error ? error : await inner.HandleAsync(query, ct);
    }
}
