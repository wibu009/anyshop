namespace AnyShop.Modules.Catalog.Domain.Products;

public sealed class Variant
{
    private Variant()
    {
    }

    internal Variant(Product product, string sku, decimal price)
    {
        Id = Guid.CreateVersion7();
        ProductId = product.Id;
        Product = product;
        Sku = sku;
        Price = price;
    }

    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }
    public Product Product { get; private set; } = null!;
    public string Sku { get; private set; } = null!;
    public decimal Price { get; private set; }

    /// <summary>Moving average cost of one piece across the shop (rule 4.2). Inventory keeps it up to date.</summary>
    public decimal AverageCost { get; private set; }

    /// <summary>Later sales use the new price. Past order lines keep their copy.</summary>
    public void ChangePrice(decimal price) => Price = price;

    public void ChangeAverageCost(decimal averageCost) => AverageCost = averageCost;
}
