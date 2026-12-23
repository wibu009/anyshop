using System.Security.Claims;
using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Infrastructure.Authentication;

/// <summary>Turns an account into the claims of a session, and back.</summary>
internal static class SessionClaims
{
    private const string ActorTypeClaim = "actor_type";

    public static ClaimsPrincipal For(User user) =>
        new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ActorTypeClaim, user.Type.ToString()),
        ], authenticationType: "password"));

    public static Guid? GetUserId(this ClaimsPrincipal? principal) =>
        Guid.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public static Actor? GetActor(this ClaimsPrincipal? principal) =>
        principal.GetUserId() is { } id && Enum.TryParse<ActorType>(principal!.FindFirstValue(ActorTypeClaim), out var type)
            ? new Actor(type, id, OnBehalfOfId: null)
            : null;
}
