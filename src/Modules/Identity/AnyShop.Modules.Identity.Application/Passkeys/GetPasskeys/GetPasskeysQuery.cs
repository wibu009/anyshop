using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Passkeys.GetPasskeys;

[SignedIn]
public sealed record GetPasskeysQuery : IQuery<IReadOnlyList<PasskeyResponse>>;

public sealed record PasskeyResponse(Guid Id, string Name, DateTimeOffset CreatedAt, DateTimeOffset? LastUsedAt);
