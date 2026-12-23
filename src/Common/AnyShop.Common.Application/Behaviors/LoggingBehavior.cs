using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using Microsoft.Extensions.Logging;

namespace AnyShop.Common.Application.Behaviors;

/// <summary>Logs refused commands. Never logs their content, which may hold passwords or customer data.</summary>
internal sealed partial class LoggingBehavior<TCommand, TResponse>(
    ICommandHandler<TCommand, TResponse> inner, ILogger<LoggingBehavior<TCommand, TResponse>> logger)
    : ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    public async Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken ct)
    {
        var result = await inner.HandleAsync(command, ct);
        if (!result.IsSuccess)
        {
            LogRefused(typeof(TCommand).Name, result.Error.Code);
        }

        return result;
    }

    [LoggerMessage(LogLevel.Information, "{Command} was refused: {Code}")]
    private partial void LogRefused(string command, string code);
}
