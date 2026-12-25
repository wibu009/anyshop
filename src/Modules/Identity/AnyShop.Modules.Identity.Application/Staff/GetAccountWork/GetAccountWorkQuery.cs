using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Identity.Application.Staff.GetAccountWork;

/// <summary>What an account did, for example after its password was stolen. The entries of the audit log have a list of their own.</summary>
/// <param name="Days">Up to 180, because sessions are kept that long.</param>
[OwnerOnly]
public sealed record GetAccountWorkQuery(Guid Id, int Days) : IQuery<AccountWorkResponse>;

/// <param name="Sessions">Newest first, also ended ones.</param>
public sealed record AccountWorkResponse(
    Guid Id, string Name, string Email, bool IsDisabled, IReadOnlyList<AccountFigure> Figures, IReadOnlyList<AccountSessionResponse> Sessions);

public sealed record AccountSessionResponse(Guid Id, string Device, string? Address, DateTimeOffset CreatedAt, DateTimeOffset LastUsedAt, bool IsOpen);
