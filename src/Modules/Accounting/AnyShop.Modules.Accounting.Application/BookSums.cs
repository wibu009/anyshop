using AnyShop.Modules.Accounting.Contracts;

namespace AnyShop.Modules.Accounting.Application;

/// <summary>The sums that a figure can begin with.</summary>
public static class BookSums
{
    private static readonly IReadOnlyDictionary<string, (Book Book, Func<BookLine, decimal> Of)> All = new Dictionary<string, (Book, Func<BookLine, decimal>)>
    {
        ["sales.net"] = (Book.Sales, l => l.Net), ["sales.tax"] = (Book.Sales, l => l.Tax), ["sales.gross"] = (Book.Sales, l => l.Net + l.Tax),
        ["purchases.net"] = (Book.Purchases, l => l.Net),
        ["expenses.net"] = (Book.Expenses, l => l.Net), ["expenses.tax"] = (Book.Expenses, l => l.Tax), ["expenses.gross"] = (Book.Expenses, l => l.Net + l.Tax),
        // The cost follows the sale, not the day on which the goods left the stock. What broke or got lost in the shop is no cost of a sale.
        ["goods.sold"] = (Book.Sales, l => l.Cost), ["goods.lost"] = (Book.Goods, l => l.Kind is "WriteOff" or "Count" ? l.Out - l.In : 0),
        ["money.in"] = (Book.Money, l => l.In), ["money.out"] = (Book.Money, l => l.Out),
    };

    public static IReadOnlyCollection<string> Names { get; } = [.. All.Keys];

    public static Book BookOf(string name) => All[name].Book;

    public static decimal Add(string name, IEnumerable<BookLine> lines, decimal? taxRate = null, IReadOnlyList<string>? kinds = null)
    {
        var (book, of) = All[name];
        return lines.Where(l => l.Book == book && (taxRate is null || l.TaxRate == taxRate) && (kinds is null || kinds.Contains(l.Kind))).Sum(of);
    }
}
