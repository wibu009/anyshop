using System.Reflection;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Common.Application.Behaviors;

/// <summary>Refuses requests that the account may not make. Runs first, so nothing else reveals anything.</summary>
internal static class AccessBehavior
{
    /// <summary>Read once for each kind of request, at startup.</summary>
    internal static class Rules<TRequest>
    {
        public static readonly AccessAttribute Access = typeof(TRequest).GetCustomAttribute<AccessAttribute>()
            ?? throw new InvalidOperationException($"{typeof(TRequest).Name} does not say who may use it. Add an access attribute.");

        public static readonly ConfirmedAttribute? Confirmed = typeof(TRequest).GetCustomAttribute<ConfirmedAttribute>();

        public static readonly PausedInEmergencyAttribute? Pause = typeof(TRequest).GetCustomAttribute<PausedInEmergencyAttribute>();
    }

    private static Error? CheckAccess<TRequest>(ICurrentAccess currentAccess) =>
        Rules<TRequest>.Access is PublicAttribute ? null : Rules<TRequest>.Access.Check(currentAccess.Get());

    private static Error? Check<TRequest>(ICurrentAccess currentAccess, TimeProvider clock)
    {
        if (Rules<TRequest>.Access is PublicAttribute)
        {
            return null;
        }

        var access = currentAccess.Get();
        return Rules<TRequest>.Access.Check(access) ?? Rules<TRequest>.Confirmed?.Check(access, clock.GetUtcNow());
    }

    internal sealed class Command<TCommand, TResponse>(
        ICommandHandler<TCommand, TResponse> inner, ICurrentAccess access, IEmergency emergency, TimeProvider clock) : ICommandHandler<TCommand, TResponse>
        where TCommand : ICommand<TResponse>
    {
        public async Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken ct) =>
            // The emergency comes first: nobody should confirm a change that is refused anyway.
            CheckAccess<TCommand>(access) is { } refused ? refused
            : Rules<TCommand>.Pause is { } pause && await emergency.IsStoppedAsync(ct) && pause.Check(access.Get(), clock.GetUtcNow()) is { } paused ? paused
            : Check<TCommand>(access, clock) is { } error ? error
            : await inner.HandleAsync(command, ct);
    }

    internal sealed class Query<TQuery, TResponse>(
        IQueryHandler<TQuery, TResponse> inner, ICurrentAccess access, TimeProvider clock) : IQueryHandler<TQuery, TResponse>
        where TQuery : IQuery<TResponse>
    {
        public async Task<Result<TResponse>> HandleAsync(TQuery query, CancellationToken ct) =>
            Check<TQuery>(access, clock) is { } error ? error : await inner.HandleAsync(query, ct);
    }
}
