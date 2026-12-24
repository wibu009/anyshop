using System.Text.Json.Nodes;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Orders.Application.Rules.GetRules;
using AnyShop.Modules.Orders.Application.Rules.TryRule;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Orders.Presentation.Rules;

internal sealed class RuleEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/rules", async (IQueryHandler<GetRulesQuery, IReadOnlyList<ShopRuleResponse>> handler, CancellationToken ct) => (await handler.HandleAsync(new GetRulesQuery(), ct)).ToOk());
        api.MapPost("/rules/try", async (JsonObject rule, string? key, IQueryHandler<TryRuleQuery, RuleTrial> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new TryRuleQuery(rule, key), ct)).ToOk());
    }
}
