using AnyShop.Common.Application.Access;
using AnyShop.Common.Domain;
using AnyShop.Common.Presentation.Results;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Common.Presentation.Endpoints;

public static class WorkEndpoints
{
    /// <summary>Only workers with this job get in, also to the instructions, which are no command that checks it.</summary>
    public static RouteGroupBuilder RequireJob(this RouteGroupBuilder work, AiJob job) => work.AddEndpointFilter(async (context, next) =>
        context.HttpContext.RequestServices.GetRequiredService<ICurrentAccess>().Find()?.Job == job ? await next(context) : ApiResults.Problem(AccessErrors.NotAllowed));
}
