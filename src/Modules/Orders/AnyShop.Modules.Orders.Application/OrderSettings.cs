using AnyShop.Modules.Configuration.Contracts;

namespace AnyShop.Modules.Orders.Application;

/// <summary>What a shop can decide about selling and returns. Every setting is changed through a configuration draft.</summary>
public static class OrderSettings
{
    private const string Selling = "Selling";
    private const string Returns = "Returns";
    private const string Receipt = "Receipts";

    public static readonly YesNoSetting PricesIncludeTax = new("prices-include-tax", Selling, "Prices include tax",
        "If not, the tax of each product type is added to the price at the counter.", true);

    public static readonly NumberSetting MaxDiscountPercent = new("max-discount-percent", Selling, "Largest discount",
        "The percentage that all discounts of one sale may take off together. 0 turns discounts off.", 100, 0, 100);

    public static readonly YesNoSetting DiscountReasonRequired = new("discount-reason-required", Selling, "Discounts need a reason",
        "The cashier has to write down why the customer gets a discount.", false);

    public static readonly NumberSetting ReturnDays = new("return-days", Returns, "Days to return goods",
        "Counted in whole days from the time of the sale, and copied to each order. 0 means goods can always come back.", 0, 0, 3650);

    public static readonly TextSetting ReceiptHeader = new("receipt-header", Receipt, "Below the shop name",
        "For example the address, the phone number and the tax code.", "", 500);

    public static readonly TextSetting ReceiptFooter = new("receipt-footer", Receipt, "At the end of the receipt",
        "For example how to return goods.", "Thank you!", 500);

    public static readonly ChoiceSetting ReceiptPaper = new("receipt-paper", Receipt, "Paper", "The width of the receipt paper.",
        "80 mm", ["58 mm", "80 mm", "A4"]);

    public static readonly ChoiceSetting ScaleLabels = new("scale-labels", Selling, "Labels of a scale begin with",
        "For labels with 13 digits: these two, five of the product, five for the grams, and one to check. The five digits are the barcode or the SKU of a product that is sold by the kilogram.",
        ScaleLabel.Off, [ScaleLabel.Off, "20", "21", "22", "23", "24", "25", "26", "27", "28", "29"]);

    public static readonly NumberSetting OfflineHours = new("offline-hours", Selling, "Hours to sell without a connection",
        "How long a till may use its saved price list. Only tills that the owner has allowed can do it.", 24, 1, 168);

    public static readonly YesNoSetting UsesTabs = new("uses-tabs", Selling, "Tables pay at the end",
        "For a café: the counter writes down what a table orders, and the guests pay when they leave.", false);

    public static readonly TextSetting Tables = new("tables", Selling, "Tables",
        "Their names with commas between them, such as 1, 2, 3, Terrace. Somebody can always type another name.", "", 1000);

    public static readonly NumberSetting AmountForPoint = new("points-amount", Selling, "Amount for one point",
        "A customer whom the shop knows earns one point for every amount like this that they pay at the counter. 0 turns points off.", 0, 0, 1_000_000_000);

    public static readonly NumberSetting PointWorth = new("point-worth", Selling, "What one point is worth",
        "So much cheaper is a sale for every point that the customer uses. 0 means that nobody can use points yet.", 0, 0, 1_000_000_000);

    internal static readonly IReadOnlyList<SettingDefinition> All =
        [ScaleLabels, OfflineHours, PricesIncludeTax, MaxDiscountPercent, DiscountReasonRequired, ReturnDays, ReceiptHeader, ReceiptFooter, ReceiptPaper, UsesTabs, Tables, AmountForPoint, PointWorth];
}
