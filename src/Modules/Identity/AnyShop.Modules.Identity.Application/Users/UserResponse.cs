using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Application.Users;

public sealed record UserResponse(Guid Id, string Email, string Type)
{
    internal static UserResponse From(User user) => new(user.Id, user.Email, user.Type.ToString());
}
