using System.Globalization;
using AnyShop.Common.Application.Secrets;

namespace AnyShop.Modules.Storefront.Application.Front;

/// <summary>
/// Links that show one draft for a short time without an account. A link carries the draft and its end, encrypted with the
/// key of the server, so nobody can make one or change it, and nothing has to be stored.
/// </summary>
internal sealed class SharedDrafts(ISecretBox secrets, TimeProvider clock)
{
    private const string Purpose = "shared-draft";
    public static readonly TimeSpan Lasts = TimeSpan.FromHours(2);

    public bool IsReady => secrets.IsReady;

    /// <param name="eventKey">The event to show, whatever day it is. Without one, the link shows the normal look, also during an event.</param>
    public (string Token, DateTimeOffset EndsAt) Share(Guid draftId, string? eventKey = null)
    {
        var end = clock.GetUtcNow() + Lasts;
        var box = secrets.Close(Purpose, string.Create(CultureInfo.InvariantCulture, $"{draftId:N} {end.ToUnixTimeSeconds()} {eventKey}"));
        // The letters that an address can carry.
        return (box.Replace('+', '-').Replace('/', '_').Replace('=', '.'), end);
    }

    /// <returns>Null if the link is wrong or too old.</returns>
    public (Guid DraftId, DateTimeOffset EndsAt, string? EventKey)? Open(string? token)
    {
        if (token is null or { Length: > 500 } || secrets.Open(Purpose, token.Replace('-', '+').Replace('_', '/').Replace('.', '='))?.Split(' ') is not [var id, var end, var key])
        {
            return null;
        }

        var endsAt = DateTimeOffset.FromUnixTimeSeconds(long.Parse(end, CultureInfo.InvariantCulture));
        return clock.GetUtcNow() < endsAt ? (Guid.ParseExact(id, "N"), endsAt, key.Length > 0 ? key : null) : null;
    }
}
