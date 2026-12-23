using AnyShop.Common.Application;
using AnyShop.Common.Domain;
using Microsoft.AspNetCore.Http;

namespace AnyShop.Modules.Identity.Infrastructure.Authentication;

internal sealed class CurrentActor(IHttpContextAccessor accessor) : ICurrentActor
{
    public Actor Get() =>
        accessor.HttpContext?.User.GetActor()
            ?? throw new InvalidOperationException("Nobody is signed in, so there is no actor to record.");
}
