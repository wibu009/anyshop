using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Pricing;

namespace AnyShop.Modules.Orders.Domain.Tabs;

/// <summary>Copies the name and the price of the moment when the guest ordered it, because that is what the menu said (rule 5.22).</summary>
public sealed class TabLine
{
    private TabLine()
    {
    }

    public Guid Id { get; private set; }
    public Guid TabId { get; private set; }
    public Guid RoundId { get; private set; }
    public int Position { get; private set; }
    public Guid VariantId { get; private set; }
    public string ProductName { get; private set; } = null!;

    /// <summary>With the names of the extras.</summary>
    public string Options { get; private set; } = null!;
    public string Sku { get; private set; } = null!;
    public IReadOnlyList<LineExtra> Extras { get; private set; } = [];
    public string? Note { get; private set; }

    /// <summary>What was in a bundle when the guest got it (rule 2.17).</summary>
    public IReadOnlyList<LineIngredient> Parts { get; private set; } = [];

    /// <summary>With the prices of the extras, without tax if the shop adds it.</summary>
    public decimal UnitPrice { get; private set; }
    public decimal Quantity { get; private set; }
    public UnitOfMeasure Unit { get; private set; }

    /// <summary>What was taken off again.</summary>
    public decimal Cancelled { get; private set; }
    public decimal Paid { get; private set; }

    /// <summary>What somebody still has to pay for.</summary>
    public decimal Open => Quantity - Cancelled - Paid;

    public static TabLine Create(PricedItem item) => new()
    {
        Id = Guid.CreateVersion7(), VariantId = item.VariantId, ProductName = item.ProductName, Options = item.Options, Sku = item.Sku, Extras = item.Extras, Note = item.Note,
        UnitPrice = item.UnitPrice, Quantity = item.Quantity, Unit = item.Unit, Parts = [.. item.Ingredients.Where(i => i.Part is not null)],
    };

    /// <summary>For the sale that pays it. The cost and the tax are the ones of the sale, as for every order.</summary>
    public PricedItem ToItem(decimal quantity, decimal unitCost, decimal taxRate, Discount? discount) =>
        new(VariantId, ProductName, Options, Sku, null, null, quantity, UnitPrice, unitCost, taxRate, discount) { Extras = Extras, Note = Note };

    internal void Join(TabRound round, int position) => (TabId, RoundId, Position) = (round.TabId, round.Id, position);

    internal void Cancel(decimal quantity)
    {
        Cancelled += quantity;
        // Somebody may have paid for a part of it, and that still has to be made as the guest wants it.
        Note = Cancelled == Quantity ? null : Note;
    }

    internal void Pay(decimal quantity)
    {
        Paid += quantity;
    }

    /// <summary>It can say something personal (rule 10.7).</summary>
    internal void ForgetNote() => Note = null;
}
