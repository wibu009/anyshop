using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Common.Application.Behaviors;

/// <summary>Counts the work of AI workers, no matter how a request arrives.</summary>
internal static class JobBehavior
{
    internal sealed class Command<TCommand, TResponse>(ICommandHandler<TCommand, TResponse> inner, IWorkMeter meter) : ICommandHandler<TCommand, TResponse>
        where TCommand : ICommand<TResponse>
    {
        public async Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken ct)
        {
            var allowed = await meter.UseAsync(read: 0, ((ICounted)command).Records, ct);
            return allowed.IsSuccess ? await inner.HandleAsync(command, ct) : allowed.Error;
        }
    }

    internal sealed class Query<TQuery, TResponse>(IQueryHandler<TQuery, TResponse> inner, IWorkMeter meter) : IQueryHandler<TQuery, TResponse>
        where TQuery : IQuery<TResponse>
    {
        public async Task<Result<TResponse>> HandleAsync(TQuery query, CancellationToken ct)
        {
            var result = await inner.HandleAsync(query, ct);
            if (!result.IsSuccess)
            {
                return result;
            }

            // A worker that reads too much does not get this answer either.
            var allowed = await meter.UseAsync(((ICounted)result.Value!).Records, changed: 0, ct);
            return allowed.IsSuccess ? result : allowed.Error;
        }
    }
}
