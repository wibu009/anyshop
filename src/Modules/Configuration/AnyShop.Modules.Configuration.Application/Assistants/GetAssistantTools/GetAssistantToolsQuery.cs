using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Configuration.Application.Assistants.GetAssistantTools;

/// <summary>What an AI assistant can do, for the owner who connects one.</summary>
[OwnerOnly]
public sealed record GetAssistantToolsQuery : IQuery<IReadOnlyList<AssistantToolResponse>>;

/// <param name="Title">For people.</param>
/// <param name="Description">What the AI reads about it.</param>
/// <param name="IsReadOnly">It only looks at something.</param>
public sealed record AssistantToolResponse(string Name, string Title, string Description, bool IsReadOnly, IReadOnlyList<string> Inputs);

/// <summary>The tools that the MCP server really has, from all modules. So the guide never tells something else.</summary>
public interface IAssistantTools
{
    IReadOnlyList<AssistantToolResponse> GetAll();
}
