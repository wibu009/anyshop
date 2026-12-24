using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Configuration.Application.Assistants.GetAssistantTools;

internal sealed class GetAssistantToolsQueryHandler(IAssistantTools tools) : IQueryHandler<GetAssistantToolsQuery, IReadOnlyList<AssistantToolResponse>>
{
    public Task<Result<IReadOnlyList<AssistantToolResponse>>> HandleAsync(GetAssistantToolsQuery query, CancellationToken ct) => Task.FromResult(Result.From(tools.GetAll()));
}
