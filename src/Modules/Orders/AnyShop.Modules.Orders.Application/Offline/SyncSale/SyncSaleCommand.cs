using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Orders.Application.CounterSales;
using AnyShop.Modules.Orders.Domain.Pricing;
using AnyShop.Modules.Orders.Domain.Rules;

namespace AnyShop.Modules.Orders.Application.Offline.SyncSale;

/// <summary>
/// A sale that happened without a connection. It is the only request whose prices the server believes, because the
/// customer has paid them already (rule 8.1). Safe to repeat.
/// </summary>
/// <param name="Number">On the receipt that the customer has.</param>
/// <param name="PricesFrom">How old the price list of the till was.</param>
/// <param name="Rules">What the rules of the shop did to it.</param>
/// <param name="Total">What the customer paid.</param>
/// <param name="Transfer">The part of it that whoever sold it saw on the bank account (rule 8.4).</param>
[Requires(Permission.Sell)]
public sealed record SyncSaleCommand(
    Guid Id, Guid TillId, string? Number, DateTimeOffset? SoldAt, Guid? SoldBy, DateTimeOffset? PricesFrom, bool? PricesIncludeTax,
    List<OfflineLine>? Lines, Discount? Discount, string? DiscountReason, decimal? Total, decimal? CashReceived, Guid? CashShiftId, List<OfflineRule>? Rules = null,
    TransferPart? Transfer = null)
    : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"order:{Id}";
}

/// <param name="UnitPrice">With the prices of the extras.</param>
public sealed record OfflineLine(Guid VariantId, decimal? Quantity, string? Serial, Discount? Discount, decimal? UnitPrice, decimal? TaxRate, decimal? RuleDiscount = null,
    IReadOnlyList<string>? Extras = null, string? Note = null);

/// <summary>What a rule of the shop did to the sale, as the till says.</summary>
public sealed record OfflineRule(string? Key, string? Name, RuleAction Do, decimal Amount, string? Text);
