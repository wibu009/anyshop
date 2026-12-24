using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Modules.Configuration.Application;
using AnyShop.Modules.Configuration.Application.Assistants.GetAssistantTools;
using AnyShop.Modules.Configuration.Domain.Drafts;
using AnyShop.Modules.Configuration.Domain.Versions;
using AnyShop.Modules.Configuration.Infrastructure.Drafts;
using AnyShop.Modules.Configuration.Infrastructure.Mcp;
using AnyShop.Modules.Configuration.Infrastructure.Versions;
using AnyShop.Modules.Configuration.Presentation.Mcp;
using AnyShop.Modules.Identity.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.AspNetCore;

namespace AnyShop.Modules.Configuration.Infrastructure;

public static class ConfigurationModule
{
    /// <param name="webUrl">Where the web app runs, for links that an AI assistant gives to the owner.</param>
    public static IServiceCollection AddConfigurationModule(this IServiceCollection services, Uri webUrl)
    {
        services.AddMcpServer(options => options.ServerInstructions = AssistantTools.Instructions)
            .WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.Stateless)
            .WithTools<ConfigurationTools>();
        services.AddAuthorizationBuilder().AddPolicy(McpAccess.Policy, policy => policy
            .AddAuthenticationSchemes(AccessPolicies.AiAssistantScheme)
            .RequireAuthenticatedUser()
            .AddRequirements(new AiAssistantRequirement()));
        return services
            .AddConfigurationApplication()
            .AddEndpoints(Presentation.AssemblyReference.Assembly)
            .AddSingleton(new WebLinks(webUrl))
            .AddSingleton<IAssistantTools, AssistantTools>()
            .AddScoped<IAuthorizationHandler, AiAssistantRequirementHandler>()
            .AddScoped<IDraftRepository, DraftRepository>()
            .AddScoped<IVersionRepository, VersionRepository>();
    }
}
