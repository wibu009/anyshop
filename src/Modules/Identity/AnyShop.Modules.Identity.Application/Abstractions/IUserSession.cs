using AnyShop.Common.Application.Access;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Application.Abstractions;

/// <summary>What the browser behind the current request remembers.</summary>
public interface IUserSession
{
    /// <summary>Recognizes the browser from now on, whoever signs in with it.</summary>
    DeviceInfo GetDevice();

    /// <param name="confirmation">If the person has just proved who they are.</param>
    Task WriteAsync(User user, Guid sessionId, Confirmation? confirmation);

    Task ForgetAsync();
}

/// <param name="Secret">Only this browser has it.</param>
/// <param name="Name">For people, for example "Chrome on Windows".</param>
public sealed record DeviceInfo(string Secret, string Name, string? Address);
