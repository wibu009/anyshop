using System.Security.Cryptography;
using System.Text;
using AnyShop.Common.Application.Data;
using AnyShop.Modules.Orders.Domain.Rules;

namespace AnyShop.Modules.Orders.Application.Rules;

/// <summary>Keeps strangers from trying codes until one works. Looking at the same cart again is no new try.</summary>
internal sealed class CouponGuesses(ITemporaryNotes notes)
{
    private const string Codes = "coupon-codes";
    private const string Known = "coupon-code";
    private const int MostCodes = 20;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(10);

    /// <param name="visitor">The network that asks.</param>
    public async Task<bool> MayTryAsync(string visitor, string? typed, CancellationToken ct)
    {
        if (RuleCoupon.Read(typed) is not { } code)
        {
            return true;
        }

        // The address itself is nobody's business.
        var (who, what) = (Hash(visitor), Hash($"{visitor} {code}"));
        if (await notes.FindLatestAsync(Known, what, ct) is not null)
        {
            return true;
        }

        if (!await notes.MayTryAsync(Codes, who, MostCodes, Window, ct))
        {
            return false;
        }

        await notes.AddAsync(Known, what, null, Window, most: 1, ct);
        return true;
    }

    private static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
