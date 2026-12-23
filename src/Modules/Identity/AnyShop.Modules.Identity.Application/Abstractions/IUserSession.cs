using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Application.Abstractions;

/// <summary>The session of the person or agent who sent the current request.</summary>
public interface IUserSession
{
    Task StartAsync(User user);
    Task EndAsync();
}
