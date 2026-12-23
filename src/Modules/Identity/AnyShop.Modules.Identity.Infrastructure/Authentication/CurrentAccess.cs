using AnyShop.Common.Application.Access;
using Microsoft.AspNetCore.Http;

namespace AnyShop.Modules.Identity.Infrastructure.Authentication;

/// <summary>The access was loaded when the session was checked.</summary>
internal sealed class CurrentAccess(IHttpContextAccessor accessor) : ICurrentAccess
{
    public Access Get() => Find() ?? throw new InvalidOperationException("Nobody is signed in, so there is no access to check.");

    public Access? Find() => accessor.HttpContext?.Features.Get<Access>();
}
