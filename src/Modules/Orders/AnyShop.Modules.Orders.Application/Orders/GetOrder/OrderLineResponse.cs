using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Domain.Pricing;

namespace AnyShop.Modules.Orders.Application.Orders.GetOrder;

/// <param name="Discount">The discount on this line alone.</param>
/// <param name="OrderDiscount">This line's part of the discount on the whole order.</param>
/// <param name="UnitCost">Empty for people who may not see costs, like the profit.</param>
/// <param name="Profit">
/// The profit at the time of sale, without tax. A later price, cost or return does not change it.
/// </param>
public sealed record OrderLineResponse(
    Guid Id, Guid VariantId, string ProductName, string Options, string Sku, string? Serial, decimal Quantity, decimal UnitPrice,
    decimal Discount, decimal OrderDiscount, decimal TaxRate, decimal TaxAmount, decimal LineTotal, decimal? UnitCost, decimal? Profit,
    decimal ReturnedQuantity,
    decimal ReturnableQuantity, string? Note, UnitOfMeasure Unit, IReadOnlyList<LinePart> Parts, int WarrantyMonths);

/// <summary>What is in one bundle.</summary>
public sealed record LinePart(string Name, decimal Amount);
