namespace AnyShop.Modules.Orders.Domain.Rules;

/// <summary>
/// A rule that the shop made itself: when it counts, what has to be true about the sale, and what happens then. It can
/// only do what is listed in <see cref="RuleAction"/>, so no rule can touch stock, payments or anything after the sale.
/// </summary>
/// <param name="Days">The business days of the week on which it counts. Empty for all.</param>
/// <param name="After">From this time of the day on. If it is later than <paramref name="Before"/>, the rule counts over midnight.</param>
/// <param name="If">All of them have to be true. Empty for every sale.</param>
/// <param name="IsAlone">Its discount does not come on top of others. The customer gets whatever is better.</param>
/// <param name="Position">Rules with a lower number come first.</param>
public sealed record ShopRule(
    string Key, string Name, RulePlace Where, DateOnly? From, DateOnly? To, IReadOnlyList<DayOfWeek> Days, TimeOnly? After, TimeOnly? Before,
    IReadOnlyList<RuleCondition> If, RuleEffect Then, bool IsAlone, int Position)
{
    /// <summary>Set if the rule only counts for whoever has the code.</summary>
    public RuleCoupon? Coupon { get; init; }
}

/// <param name="MostUses">How many orders can use the code. Cancelled ones do not count.</param>
/// <param name="MostPerCustomer">The same for one phone number.</param>
public sealed record RuleCoupon(string Code, int? MostUses, int? MostPerCustomer)
{
    /// <returns>The code as the shop writes it. Null if nothing like it can be one.</returns>
    public static string? Read(string? typed)
    {
        var code = typed?.Trim().ToUpperInvariant();
        return code is { Length: >= 3 and <= 30 } && code.All(c => char.IsAsciiLetterOrDigit(c) || c == '-') ? code : null;
    }
}

public enum RulePlace
{
    Everywhere,
    Counter,
    Web,
}

/// <summary>One product, all products of a kind, or everything if both are empty.</summary>
public sealed record RuleGoods(string? Kind, Guid? ProductId)
{
    public bool Has(RuleLine line) => ProductId is { } id ? id == line.ProductId : Kind is null || Kind == line.Kind;
}

public enum RuleFact
{
    /// <summary>What the goods cost before all discounts.</summary>
    Amount,

    /// <summary>How many pieces.</summary>
    Pieces,

    /// <summary>How many different products.</summary>
    Products,
}

public sealed record RuleCondition(RuleFact What, RuleGoods Of, decimal? AtLeast, decimal? AtMost);

public enum RuleAction
{
    /// <summary>A percentage less for the goods.</summary>
    Percent,

    /// <summary>An amount less for all these goods together.</summary>
    Amount,

    /// <summary>Of every so many pieces, the cheapest one is free.</summary>
    CheapestFree,

    /// <summary>The customer pays nothing for the delivery.</summary>
    FreeDelivery,

    /// <summary>The shop does not sell this.</summary>
    Refuse,

    /// <summary>The cashier, or the customer in the web shop, has to confirm something first.</summary>
    Confirm,

    /// <summary>The cashier or the customer reads something.</summary>
    Remind,
}

/// <param name="Of">What gets cheaper.</param>
/// <param name="Every">Only for <see cref="RuleAction.CheapestFree"/>.</param>
/// <param name="Text">What people read.</param>
public sealed record RuleEffect(RuleAction Do, RuleGoods Of, decimal? Percent, decimal? Amount, int? Every, string? Text)
{
    public bool IsDiscount => Do is RuleAction.Percent or RuleAction.Amount or RuleAction.CheapestFree;
}
