using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Domain.Orders;

/// <summary>Copies everything it needs from the product at the time of sale (rule 5.6). Never edited.</summary>
public sealed class OrderLine
{
    private OrderLine()
    {
    }

    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public int Position { get; private set; }
    public Guid VariantId { get; private set; }
    public string ProductName { get; private set; } = null!;
    public string Sku { get; private set; } = null!;
    public decimal Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal LineTotal { get; private set; }

    /// <summary>The average cost of one piece when it was sold (rule 4.3).</summary>
    public decimal UnitCost { get; private set; }

    public static OrderLine Create(
        int position, Guid variantId, string productName, string sku, decimal quantity, decimal unitPrice, decimal unitCost,
        Currency currency) =>
        new()
        {
            Id = Guid.CreateVersion7(), Position = position, VariantId = variantId, ProductName = productName, Sku = sku,
            Quantity = quantity, UnitPrice = unitPrice, LineTotal = currency.Round(unitPrice * quantity), UnitCost = unitCost,
        };
}
