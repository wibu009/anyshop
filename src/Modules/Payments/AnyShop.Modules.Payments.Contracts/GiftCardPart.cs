namespace AnyShop.Modules.Payments.Contracts;

/// <summary>What a gift card pays.</summary>
/// <param name="Code">As the customer or a scanner typed it.</param>
public sealed record GiftCardPart(string Code, decimal Amount)
{
    /// <summary>The same code can be typed in several ways.</summary>
    public static string Clean(string? code) => string.Concat((code ?? "").Where(c => c is not ('-' or ' '))).ToUpperInvariant();
}

/// <summary>Where the money of a refund goes.</summary>
/// <param name="GiftCards">What goes back to the cards that paid.</param>
/// <param name="Rest">What the customer gets.</param>
public sealed record RefundSplit(IReadOnlyList<GiftCardShare> GiftCards, decimal Rest);

/// <param name="LastFour">The end of its code.</param>
public sealed record GiftCardShare(string LastFour, decimal Amount);
