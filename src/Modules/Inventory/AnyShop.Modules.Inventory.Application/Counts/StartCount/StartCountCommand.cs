using AnyShop.Common.Application.Access;

namespace AnyShop.Modules.Inventory.Application.Counts.StartCount;

/// <param name="VariantIds">What to count, or empty for everything that ever had stock at the location.</param>
[Requires(Permission.AdjustStock)]
public sealed record StartCountCommand(Guid Id, Guid LocationId, List<Guid>? VariantIds) : CountCommand(Id);
