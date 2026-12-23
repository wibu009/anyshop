using AnyShop.Common.Application.Access;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Infrastructure.Authentication;

internal sealed class CookieSession(IHttpContextAccessor accessor) : IUserSession
{
    private HttpContext Context => accessor.HttpContext
        ?? throw new InvalidOperationException("A session needs a request.");

    public Task StartAsync(User user, Confirmation? confirmation) => Context.SignInAsync(SessionClaims.For(user, confirmation));

    public Task EndAsync() => Context.SignOutAsync();
}
