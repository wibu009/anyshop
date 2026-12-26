using System.Net;
using System.Net.Sockets;
using AnyShop.Modules.Orders.Application.Accounts;
using Microsoft.AspNetCore.Http;

namespace AnyShop.Modules.Orders.Infrastructure.Accounts;

/// <summary>The cookie of a customer. Scripts cannot read it, and other sites cannot send it.</summary>
internal sealed class VisitorCookie(IHttpContextAccessor accessor, VisitorCookieRules rules) : IVisitorCookie
{
    private const string Name = "anyshop.visitor";

    private HttpContext Context => accessor.HttpContext ?? throw new InvalidOperationException("There is no request, so no browser is behind it.");

    /// <summary>Work without a request belongs to nobody.</summary>
    public string? Secret => accessor.HttpContext?.Request.Cookies[Name];

    public string Network => Context.Connection.RemoteIpAddress is not { } address ? ""
        // One connection has many IPv6 addresses, but only one network.
        : address.AddressFamily == AddressFamily.InterNetworkV6 && !address.IsIPv4MappedToIPv6 ? new IPAddress([.. address.GetAddressBytes().AsSpan(0, 8), .. new byte[8]]).ToString() : address.MapToIPv4().ToString();

    public void Write(string secret, TimeSpan lifetime) => Context.Response.Cookies.Append(Name, secret, Options(lifetime));

    public void Forget() => Context.Response.Cookies.Delete(Name, Options(null));

    private CookieOptions Options(TimeSpan? lifetime) =>
        new() { HttpOnly = true, SameSite = SameSiteMode.Strict, Secure = !rules.AllowHttp || Context.Request.IsHttps, Path = "/", MaxAge = lifetime, IsEssential = true };
}

/// <param name="AllowHttp">Only on the computer of a developer.</param>
internal sealed record VisitorCookieRules(bool AllowHttp);
