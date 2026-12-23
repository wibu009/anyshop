namespace AnyShop.Modules.Configuration.Contracts;

/// <summary>The name of the shop and how it writes numbers.</summary>
public static class ShopFormat
{
    private const string Group = "Shop";

    public static readonly TextSetting Name = new("shop-name", Group, "Shop name", "Shown on every page and at the top of every receipt.", "", 100);

    public static readonly ChoiceSetting NumberFormat = new("number-format", Group, "Numbers",
        "How amounts and quantities are written. It never changes the amounts themselves.", "1,234.56", ["1,234.56", "1.234,56", "1 234,56"]);

    public static readonly ChoiceSetting CurrencyDisplay = new("currency-display", Group, "Currency",
        "Show the code of the currency, such as VND, or its symbol, such as ₫.", "Code", ["Code", "Symbol"]);

    public static readonly IReadOnlyList<SettingDefinition> All = [Name, NumberFormat, CurrencyDisplay];
}
