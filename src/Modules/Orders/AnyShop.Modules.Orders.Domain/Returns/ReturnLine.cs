using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Pricing;

namespace AnyShop.Modules.Orders.Domain.Returns;

public sealed class ReturnLine
{
    private ReturnLine()
    {
    }

    public Guid Id { get; private set; }
    public Guid ReturnId { get; private set; }
    public Guid OrderLineId { get; private set; }
    public decimal Quantity { get; private set; }
    public ReturnCondition Condition { get; private set; }

    /// <summary>What the customer paid for these pieces. All returns of a line add up to exactly its total.</summary>
    public decimal Amount { get; private set; }

    /// <summary>The tax inside the amount.</summary>
    public decimal TaxAmount { get; private set; }

    /// <param name="before">How many pieces of the line came back earlier.</param>
    internal static ReturnLine Create(OrderLine line, ReturnedItem item, decimal before, Currency currency)
    {
        var after = before + item.Quantity;
        return new ReturnLine
        {
            Id = Guid.CreateVersion7(), OrderLineId = line.Id, Quantity = item.Quantity, Condition = item.Condition,
            Amount = Proration.Between(line.LineTotal, before, after, line.Quantity, currency),
            TaxAmount = Proration.Between(line.TaxAmount, before, after, line.Quantity, currency),
        };
    }
}
