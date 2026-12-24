using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Orders.Domain.Pricing;

namespace AnyShop.Modules.Orders.Application.Offline.SyncSale;

/// <summary>
/// A sale that happened without a connection. It is the only request whose prices the server believes, because the
/// customer has paid them already (rule 8.1). Safe to repeat.
/// </summary>
/// <param name="Number">On the receipt that the customer has.</param>
/// <param name="PricesFrom">How old the price list of the till was.</param>
/// <param name="Total">What the customer paid.</param>
[Requires(Permission.Sell)]
public sealed record SyncSaleCommand(
    Guid Id, Guid TillId, string? Number, DateTimeOffset? SoldAt, Guid? SoldBy, DateTimeOffset? PricesFrom, bool? PricesIncludeTax,
    List<OfflineLine>? Lines, Discount? Discount, string? DiscountReason, decimal? Total, decimal? CashReceived, Guid? CashShiftId)
    : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"order:{Id}";
}

public sealed record OfflineLine(Guid VariantId, decimal? Quantity, string? Serial, Discount? Discount, decimal? UnitPrice, decimal? TaxRate);
