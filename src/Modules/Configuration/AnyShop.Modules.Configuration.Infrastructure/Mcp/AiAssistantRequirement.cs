using AnyShop.Modules.Configuration.Application.Features;
using AnyShop.Modules.Configuration.Contracts;
using Microsoft.AspNetCore.Authorization;

namespace AnyShop.Modules.Configuration.Infrastructure.Mcp;

/// <summary>The feature must be turned on in the published configuration.</summary>
internal sealed class AiAssistantRequirement : IAuthorizationRequirement;

internal sealed class AiAssistantRequirementHandler(IFeatures features) : AuthorizationHandler<AiAssistantRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, AiAssistantRequirement requirement)
    {
        if (await features.IsEnabledAsync(AiAssistantFeature.Key, CancellationToken.None))
        {
            context.Succeed(requirement);
        }
    }
}
