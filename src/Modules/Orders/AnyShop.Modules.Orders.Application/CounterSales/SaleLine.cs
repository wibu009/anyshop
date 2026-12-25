using AnyShop.Common.Domain;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Domain.Pricing;
using AnyShop.Modules.Orders.Domain.Tabs;

namespace AnyShop.Modules.Orders.Application.CounterSales;

/// <param name="Serial">The piece, only for products that are counted by serial number. Then the quantity can be left out.</param>
/// <param name="Extras">What the customer chose, for example <c>topping/pearls</c>.</param>
/// <param name="Note">What the customer asks for.</param>
/// <param name="TabLineId">Set if a table ordered it before (rule 5.22). Then the price and the extras are known already.</param>
public sealed record SaleLine(Guid VariantId, decimal? Quantity, string? Serial = null, Discount? Discount = null, IReadOnlyList<string>? Extras = null, string? Note = null,
    Guid? TabLineId = null)
{
    /// <summary>What the tab says about it. The sale takes the name, the price and the extras from there.</summary>
    internal TabLine? Ordered { get; init; }

    internal Extras Choice => new(Extras, Note);

    internal SaleLine Clean()
    {
        var (extras, note) = Choice.Clean();
        var line = this with { Extras = extras, Note = note };
        return Serial is null ? line : line with { Quantity = 1, Serial = SerialNumber.Clean(Serial) };
    }
}
