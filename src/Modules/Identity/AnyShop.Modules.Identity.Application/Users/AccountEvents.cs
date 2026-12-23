using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Application.Users;

internal static class AccountEvents
{
    public static AuditEvent For(User user, string action, string summary) => new($"account.{action}", "Account", user.Id.ToString(), summary);

    /// <summary>For events before anyone is signed in.</summary>
    public static AuditEvent By(User user, string action, string summary) => For(user, action, summary) with { Actor = user.ToActor() };
}
