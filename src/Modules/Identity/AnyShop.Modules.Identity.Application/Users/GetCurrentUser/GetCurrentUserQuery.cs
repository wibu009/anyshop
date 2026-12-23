using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Users.GetCurrentUser;

public sealed record GetCurrentUserQuery : IQuery<UserResponse>;
