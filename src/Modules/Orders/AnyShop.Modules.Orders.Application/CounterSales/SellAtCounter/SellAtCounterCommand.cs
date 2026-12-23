using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.CounterSales.SellAtCounter;

/// <param name="Id">Chosen by the client, so it can repeat the command safely (rule 5.9).</param>
/// <param name="ExpectedTotal">The total the customer saw. The sale fails if the server's total differs (rule 5.10).</param>
public sealed record SellAtCounterCommand(Guid Id, Guid LocationId, List<SaleLine>? Lines, decimal? ExpectedTotal)
    : ICommand<SaveOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"order:{Id}";
}
