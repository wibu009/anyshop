using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Inventory.Application.Reorder.SuggestReorder;

/// <summary>Suggestions replace the open ones for the same products. They change nothing until a person decides.</summary>
[Job(AiJob.Reorder)]
public sealed record SuggestReorderCommand(List<SuggestionInput>? Suggestions) : ICommand<int>, ITransactionalCommand, ICounted
{
    int ICounted.Records => Suggestions?.Count ?? 0;

    string ITransactionalCommand.LockKey => "reorder-suggestions";
}

/// <param name="Reason">One sentence for the person who decides.</param>
public sealed record SuggestionInput(Guid VariantId, Guid LocationId, decimal? Quantity, string? Reason);
