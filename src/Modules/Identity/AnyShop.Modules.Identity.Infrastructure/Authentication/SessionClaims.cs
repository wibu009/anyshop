using System.Security.Claims;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Identity.Infrastructure.Authentication;

/// <summary>Turns an account into the claims of a session, and back.</summary>
internal static class SessionClaims
{
    private const string ActorTypeClaim = "actor_type";
    private const string OnBehalfOfClaim = "actor_on_behalf_of";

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

    public static Guid? GetUserId(this ClaimsPrincipal? principal) =>
        Guid.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public static Actor? GetActor(this ClaimsPrincipal? principal) =>
        principal.GetUserId() is { } id && Enum.TryParse<ActorType>(principal!.FindFirstValue(ActorTypeClaim), out var type)
            ? new Actor(type, id, Guid.TryParse(principal!.FindFirstValue(OnBehalfOfClaim), out var person) ? person : null)
            : null;
}
