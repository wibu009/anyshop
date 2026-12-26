namespace AnyShop.Modules.Configuration.Contracts;

/// <summary>The name of the shop, how it writes numbers, and what every page has to know.</summary>
public static class ShopFormat
{
    private const string Group = "Shop";

    public static readonly TextSetting Name = new("shop-name", Group, "Shop name", "Shown on every page and at the top of every receipt.", "", 100);

    public static readonly ChoiceSetting NumberFormat = new("number-format", Group, "Numbers",
        "How amounts and quantities are written. It never changes the amounts themselves.", "1,234.56", ["1,234.56", "1.234,56", "1 234,56"]);

    public static readonly ChoiceSetting CurrencyDisplay = new("currency-display", Group, "Currency",
        "Show the code of the currency, such as VND, or its symbol, such as ₫.", "Code", ["Code", "Symbol"]);

    public static readonly ChoiceSetting TimeZone = new("time-zone", Group, "Time zone",
        "Reports count a sale on the day that it is in the shop. All times are stored in a way that does not depend on it.", "Asia/Ho_Chi_Minh",
        [
            "Africa/Cairo", "Africa/Johannesburg", "Africa/Lagos", "Africa/Nairobi", "America/Argentina/Buenos_Aires", "America/Bogota", "America/Chicago",
            "America/Denver", "America/Halifax", "America/Lima", "America/Los_Angeles", "America/Mexico_City", "America/New_York", "America/Phoenix",
            "America/Santiago", "America/Sao_Paulo", "America/St_Johns", "America/Toronto", "America/Vancouver", "Asia/Bangkok", "Asia/Colombo", "Asia/Dhaka",
            "Asia/Dubai", "Asia/Ho_Chi_Minh", "Asia/Hong_Kong", "Asia/Jakarta", "Asia/Jerusalem", "Asia/Karachi", "Asia/Kathmandu", "Asia/Kolkata",
            "Asia/Kuala_Lumpur", "Asia/Manila", "Asia/Riyadh", "Asia/Seoul", "Asia/Shanghai", "Asia/Singapore", "Asia/Taipei", "Asia/Tashkent", "Asia/Tokyo",
            "Asia/Yangon", "Atlantic/Azores", "Atlantic/Reykjavik", "Australia/Adelaide", "Australia/Brisbane", "Australia/Darwin", "Australia/Perth",
            "Australia/Sydney", "Europe/Athens", "Europe/Berlin", "Europe/Helsinki", "Europe/Istanbul", "Europe/Kyiv", "Europe/Lisbon", "Europe/London",
            "Europe/Madrid", "Europe/Moscow", "Europe/Paris", "Europe/Rome", "Europe/Warsaw", "Pacific/Auckland", "Pacific/Honolulu", "UTC",
        ]);

    public static readonly NumberSetting DayStart = new("day-start-hour", Group, "Hour at which a new day begins",
        "A shop that is open after midnight can count those sales to the evening before. For example 4, if it closes at 3.", 0, 0, 12);

    public static readonly YesNoSetting UsesMakingList = new("uses-making-list", "Selling", "A list of what to make",
        "For whoever makes the drinks and dishes: a page shows every order until it is made.", false);

    public static readonly YesNoSetting UsesTableCodes = new("uses-table-codes", "Selling", "Guests order with a code on the table",
        "They scan it with their phones and choose from the menu. Somebody at the counter accepts every order. Tables have to pay at the end for this.", false);

    public static readonly YesNoSetting UsesGiftCards = new("uses-gift-cards", "Selling", "Gift cards",
        "The counter sells cards with money on them, and customers pay with them. The shop owes the money until it is spent. Some countries have rules about gift cards, so ask your accountant.", false);

    public static readonly YesNoSetting UsesRepairs = new("uses-repairs", "Returns", "Repairs",
        "The shop takes in things of customers and repairs them, under warranty or for money. Every one has a number and a link for the customer.", false);

    public static readonly YesNoSetting UsesAccounts = new("web-accounts", "Web shop", "Customers can sign in",
        "With a code that the shop sends to their email address, so nobody needs a password. They find their orders, addresses, wish list and points again. Ordering without an account stays possible. The server needs a mail server.", false);

    public static readonly YesNoSetting UsesReviews = new("web-reviews", "Web shop", "Customers can write reviews",
        "Only about products that they bought, and somebody of the shop approves every review before others see it.", false);

    /// <summary>A small server image can come without time zones. That has to be noticed at the start, and not in the first report.</summary>
    public static void CheckTimeZones()
    {
        if (TimeZone.Choices.FirstOrDefault(zone => !TimeZoneInfo.TryFindSystemTimeZoneById(zone, out _)) is { } missing)
        {
            throw new InvalidOperationException($"This computer does not know the time zone {missing}. Install the time zone data of the system, for example the package tzdata.");
        }
    }

    public static readonly IReadOnlyList<SettingDefinition> All = [Name, NumberFormat, CurrencyDisplay, TimeZone, DayStart, UsesMakingList, UsesTableCodes, UsesGiftCards, UsesRepairs, UsesAccounts, UsesReviews];
}
