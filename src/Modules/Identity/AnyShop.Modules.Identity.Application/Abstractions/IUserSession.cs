using AnyShop.Common.Application.Access;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Abstractions;

/// <summary>The session of the person or agent who sent the current request.</summary>
public interface IUserSession
{
    /// <summary>Starts a session, or replaces the current one.</summary>
    /// <param name="confirmation">If the person has just proved who they are.</param>
    Task StartAsync(User user, Confirmation? confirmation);
    Task EndAsync();
}
