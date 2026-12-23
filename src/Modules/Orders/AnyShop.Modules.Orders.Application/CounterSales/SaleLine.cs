using AnyShop.Common.Domain;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Domain.Pricing;

namespace AnyShop.Modules.Orders.Application.CounterSales;

/// <param name="Serial">The piece, only for products that are counted by serial number. Then the quantity can be left out.</param>
public sealed record SaleLine(Guid VariantId, decimal? Quantity, string? Serial = null, Discount? Discount = null)
{
    internal SaleLine Clean() => Serial is null ? this : this with { Quantity = 1, Serial = SerialNumber.Clean(Serial) };
}
