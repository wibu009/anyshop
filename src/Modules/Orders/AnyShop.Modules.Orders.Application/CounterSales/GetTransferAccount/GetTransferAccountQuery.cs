using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Orders.Application.CounterSales.GetTransferAccount;

/// <summary>Where customers at the counter send their money. The till makes the code for their banking app from it.</summary>
[Requires(Permission.TakeTransfers, Permission.ConfirmPayments)]
public sealed record GetTransferAccountQuery : IQuery<TransferAccountResponse>;

/// <param name="Account">Null until the owner sets one on the page "Security".</param>
public sealed record TransferAccountResponse(PayoutAccount? Account);

internal sealed class GetTransferAccountQueryHandler(IPayoutAccount payout) : IQueryHandler<GetTransferAccountQuery, TransferAccountResponse>
{
    public async Task<Result<TransferAccountResponse>> HandleAsync(GetTransferAccountQuery query, CancellationToken ct) =>
        new TransferAccountResponse(await payout.GetAsync(ct));
}
