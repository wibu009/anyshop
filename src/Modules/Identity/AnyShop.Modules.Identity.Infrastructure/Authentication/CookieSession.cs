using System.Buffers.Text;
using System.Security.Cryptography;
using AnyShop.Common.Application.Access;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace AnyShop.Modules.Identity.Infrastructure.Authentication;

internal sealed class CookieSession(IHttpContextAccessor accessor, IOptionsMonitor<CookieAuthenticationOptions> options) : IUserSession
{
    private const string DeviceCookie = "anyshop_device";

    /// <summary>The longest that browsers keep one.</summary>
    private static readonly TimeSpan DeviceLifetime = TimeSpan.FromDays(400);

    private HttpContext Context => accessor.HttpContext
        ?? throw new InvalidOperationException("A session needs a request.");

    public DeviceInfo GetDevice()
    {
        var secret = Context.Request.Cookies[DeviceCookie] is { Length: 43 } known ? known : Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        // The same protection as the cookie of the session.
        var cookie = options.Get(CookieAuthenticationDefaults.AuthenticationScheme).Cookie.Build(Context);
        cookie.MaxAge = DeviceLifetime;
        Context.Response.Cookies.Append(DeviceCookie, secret, cookie);
        return new DeviceInfo(secret, DeviceNames.Of(Context.Request.Headers.UserAgent), Context.GetAddress());
    }

    public Task WriteAsync(User user, Guid sessionId, Confirmation? confirmation) =>
        Context.SignInAsync(SessionClaims.For(user, sessionId, confirmation));

    public Task ForgetAsync() => Context.SignOutAsync();
}

internal static class RequestAddress
{
    public static string? GetAddress(this HttpContext context) => context.Connection.RemoteIpAddress is { } address
        ? (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).ToString() : null;
}
