using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Domain.Pricing;

namespace AnyShop.Modules.Orders.Domain.Orders;

/// <summary>Copies everything it needs from the product at the time of sale (rule 5.6). Never edited, except for a cost that nobody could know yet.</summary>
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

    /// <summary>For people, with the extras, for example <c>Size: M, Topping: Pearls</c>.</summary>
    public string Options { get; private set; } = null!;
    public string Sku { get; private set; } = null!;

    /// <summary>What the customer chose for it. The unit price contains it already.</summary>
    public IReadOnlyList<LineExtra> Extras { get; private set; } = [];

    /// <summary>What one piece is made of. The unit cost contains it already.</summary>
    public IReadOnlyList<LineIngredient> Ingredients { get; private set; } = [];

    /// <summary>What is in a bundle. These are goods like all others: they are held, sold and brought back (rule 2.17).</summary>
    public IEnumerable<LineIngredient> GetParts() => Ingredients.Where(i => i.Part is not null);

    /// <summary>Only while the order is made. Afterwards, the order has it: see <see cref="Order.NoteOf"/>.</summary>
    public string? NewNote { get; private set; }

    /// <summary>The piece with a serial number, if the product has them.</summary>
    public Guid? UnitId { get; private set; }
    public string? Serial { get; private set; }
    public decimal Quantity { get; private set; }

    /// <summary>What the quantity, the price and the cost are about.</summary>
    public UnitOfMeasure Unit { get; private set; }
    /// <summary>The warranty that the shop gave with this sale (rule 7.11). Later changes do not touch it. 0 for none.</summary>
    public int WarrantyMonths { get; private set; }
    public decimal UnitPrice { get; private set; }

    /// <summary>The discount on this line alone.</summary>
    public decimal Discount { get; private set; }

    /// <summary>This line's part of the discount on the whole order (rule 1.5).</summary>
    public decimal OrderDiscount { get; private set; }
    public decimal TaxRate { get; private set; }

    /// <summary>A part of the line total, whether the price included it or not.</summary>
    public decimal TaxAmount { get; private set; }

    /// <summary>What the customer pays for this line.</summary>
    public decimal LineTotal { get; private set; }

    /// <summary>What one piece cost when it was sold (rule 4.3).</summary>
    public decimal UnitCost { get; private set; }

    /// <summary>The goods were not there when the customer ordered, so nobody knew their cost until now (rule 5.26).</summary>
    internal void KnowCost(decimal unitCost) => UnitCost = unitCost;

    /// <param name="price">After all discounts.</param>
    internal static OrderLine Create(
        int position, PricedItem item, decimal discount, decimal orderDiscount, decimal price, bool priceIncludesTax, Currency currency)
    {
        var tax = currency.Round(price * item.TaxRate / (priceIncludesTax ? 100 + item.TaxRate : 100));
        return new OrderLine
        {
            Id = Guid.CreateVersion7(), Position = position, VariantId = item.VariantId, ProductName = item.ProductName,
            Options = item.Options, Sku = item.Sku, UnitId = item.UnitId, Serial = item.Serial, Quantity = item.Quantity, Unit = item.Unit, WarrantyMonths = item.WarrantyMonths,
            UnitPrice = item.UnitPrice, Discount = discount, OrderDiscount = orderDiscount, TaxRate = item.TaxRate, TaxAmount = tax,
            LineTotal = priceIncludesTax ? price : price + tax, UnitCost = item.UnitCost,
            Extras = item.Extras, Ingredients = item.Ingredients, NewNote = item.Note,
        };
    }
}
