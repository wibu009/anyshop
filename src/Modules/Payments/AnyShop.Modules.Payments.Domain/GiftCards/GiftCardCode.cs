using System.Security.Cryptography;
using System.Text;

namespace AnyShop.Modules.Payments.Domain.GiftCards;

/// <summary>
/// 16 letters and digits, for example <c>7K3M-X9QP-2HTR-B4WD</c>. The browser of the counter chooses it at random, as the one of
/// a customer does for the link to an order, so a lost answer never leaves a card that nobody can use.
/// </summary>
public sealed record GiftCardCode
{
    private const int Length = 16;

    /// <summary>Without letters that look like digits.</summary>
    private const string Signs = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
    private readonly string _text;

    private GiftCardCode(string text) => _text = text;

    /// <summary>It has 80 random bits, so nobody finds it by trying, and it needs no salt.</summary>
    public string Hash => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(_text)));
    public string LastFour => _text[^4..];

    /// <summary>Never the code itself, so it cannot get into a log by accident.</summary>
    public override string ToString() => $"…{LastFour}";

    /// <summary>People type it with spaces, small letters or without the lines.</summary>
    /// <returns>Null if it cannot be a code.</returns>
    public static GiftCardCode? Read(string? text)
    {
        if (text is null or { Length: > 40 })
        {
            return null;
        }

        var clean = new string([.. text.Where(c => c is not ('-' or ' '))]).ToUpperInvariant();
        return clean.Length == Length && clean.All(Signs.Contains) ? new GiftCardCode(clean) : null;
    }
}
