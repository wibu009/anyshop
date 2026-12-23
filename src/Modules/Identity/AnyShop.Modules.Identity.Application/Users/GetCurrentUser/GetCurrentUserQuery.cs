using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Users.GetCurrentUser;

[SignedIn]
public sealed record GetCurrentUserQuery : IQuery<UserResponse>;
