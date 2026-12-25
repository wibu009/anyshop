using System.Globalization;
using System.Security.Claims;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Infrastructure.Authentication;

/// <summary>Turns an account into the claims of a session, and back.</summary>
internal static class SessionClaims
{
    private const string ActorTypeClaim = "actor_type";
    private const string OnBehalfOfClaim = "actor_on_behalf_of";
    private const string SessionClaim = "session";
    private const string VersionClaim = "session_version";
    private const string ConfirmedAtClaim = "confirmed_at";
    private const string ConfirmedWithPasskeyClaim = "confirmed_with_passkey";

    public static ClaimsPrincipal For(Actor actor, string authenticationType)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, actor.Id.ToString()),
            new Claim(ActorTypeClaim, actor.Type.ToString()),
        ], authenticationType);
        if (actor.OnBehalfOfId is { } person)
        {
            identity.AddClaim(new Claim(OnBehalfOfClaim, person.ToString()));
        }

        return new ClaimsPrincipal(identity);
    }

    /// <summary>A browser session. The cookie is encrypted, so the browser cannot change any of this.</summary>
    public static ClaimsPrincipal For(User user, Guid sessionId, Confirmation? confirmation)
    {
        var principal = For(user.ToActor(), "session");
        var identity = (ClaimsIdentity)principal.Identity!;
        identity.AddClaim(new Claim(SessionClaim, sessionId.ToString()));
        identity.AddClaim(new Claim(VersionClaim, user.SessionVersion.ToString(CultureInfo.InvariantCulture)));
        if (confirmation is not null)
        {
            identity.AddClaim(new Claim(ConfirmedAtClaim, confirmation.At.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture)));
            identity.AddClaim(new Claim(ConfirmedWithPasskeyClaim, confirmation.WithPasskey.ToString()));
        }

        return principal;
    }

    public static Guid? GetUserId(this ClaimsPrincipal? principal) =>
        Guid.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    /// <summary>Null for a session from before they had numbers.</summary>
    public static Guid? GetSessionId(this ClaimsPrincipal? principal) =>
        Guid.TryParse(principal?.FindFirstValue(SessionClaim), out var id) ? id : null;

    /// <summary>Null for a session from before versions existed.</summary>
    public static int? GetSessionVersion(this ClaimsPrincipal? principal) =>
        int.TryParse(principal?.FindFirstValue(VersionClaim), CultureInfo.InvariantCulture, out var version) ? version : null;

    public static Confirmation? GetConfirmation(this ClaimsPrincipal? principal) =>
        long.TryParse(principal?.FindFirstValue(ConfirmedAtClaim), CultureInfo.InvariantCulture, out var at)
            ? new Confirmation(DateTimeOffset.FromUnixTimeMilliseconds(at), principal!.FindFirstValue(ConfirmedWithPasskeyClaim) == bool.TrueString)
            : null;

    public static Actor? GetActor(this ClaimsPrincipal? principal) =>
        principal.GetUserId() is { } id && Enum.TryParse<ActorType>(principal!.FindFirstValue(ActorTypeClaim), out var type)
            ? new Actor(type, id, Guid.TryParse(principal!.FindFirstValue(OnBehalfOfClaim), out var person) ? person : null)
            : null;
}
