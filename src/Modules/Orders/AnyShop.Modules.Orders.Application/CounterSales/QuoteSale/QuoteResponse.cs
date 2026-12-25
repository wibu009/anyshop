using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Application.Rules;

namespace AnyShop.Modules.Orders.Application.CounterSales.QuoteSale;

/// <param name="Subtotal">The prices before discounts.</param>
/// <param name="Tax">A part of the total.</param>
/// <param name="PointsDiscount">The part of the discount that the points of the customer pay.</param>
/// <param name="EarnsPoints">What the customer earns with it.</param>
/// <param name="CodeProblem">Why the code of the customer does nothing.</param>
/// <param name="Rules">What the rules of the shop did, and what the cashier has to confirm.</param>
public sealed record QuoteResponse(
    string Currency, decimal Subtotal, decimal Discount, decimal Tax, decimal Total, IReadOnlyList<QuoteLineResponse> Lines, IReadOnlyList<RuleResponse> Rules, string? CodeProblem = null,
    decimal PointsDiscount = 0, long EarnsPoints = 0)
{
    internal static QuoteResponse From(PricedSale sale, Currency currency)
    {
        var lines = sale.Lines;
        return new(currency.Code, lines.Sum(l => currency.Round(l.UnitPrice * l.Quantity)), lines.Sum(l => l.Discount + l.OrderDiscount),
            lines.Sum(l => l.TaxAmount), lines.Sum(l => l.LineTotal),
            [.. lines.Select(l => new QuoteLineResponse(l.VariantId, l.Serial, l.Quantity, l.UnitPrice, l.Discount + l.OrderDiscount, l.TaxAmount, l.LineTotal))],
            RuleResponse.From(sale.Rules), sale.Rules.CouponProblem?.Message, sale.PointsDiscount);
    }
}

/// <param name="Discount">With this line's part of the discount on the whole sale.</param>
public sealed record QuoteLineResponse(
    Guid VariantId, string? Serial, decimal Quantity, decimal UnitPrice, decimal Discount, decimal Tax, decimal LineTotal);
