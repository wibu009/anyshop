using AnyShop.Common.Application.Access;

namespace AnyShop.Modules.Inventory.Application.Counts.EnterCounts;

/// <param name="Counted">Empty, without serial numbers, if nobody counted the product after all.</param>
/// <param name="Serials">The serial numbers that were found, only for products that are counted by serial number.</param>
public sealed record CountedLine(Guid VariantId, decimal? Counted, List<string>? Serials = null);

/// <summary>Saves what was counted so far. Lines that are not mentioned stay as they are.</summary>
[Requires(Permission.AdjustStock)]
public sealed record EnterCountsCommand(Guid Id, List<CountedLine>? Lines) : CountCommand(Id);
