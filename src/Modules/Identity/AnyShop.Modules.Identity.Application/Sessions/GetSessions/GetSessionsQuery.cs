using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Sessions.GetSessions;

/// <summary>Where the own account is signed in now.</summary>
[SignedIn]
public sealed record GetSessionsQuery : IQuery<IReadOnlyList<SessionResponse>>;

/// <param name="Address">The network address, which tells people little, but an expert a lot after a break-in.</param>
/// <param name="IsCurrent">The browser that asks.</param>
public sealed record SessionResponse(Guid Id, string Device, string? Address, DateTimeOffset CreatedAt, DateTimeOffset LastUsedAt, bool IsCurrent);
