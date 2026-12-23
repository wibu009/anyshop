using AnyShop.Common.Application.Access;

namespace AnyShop.Modules.Inventory.Application.Counts.CancelCount;

[Requires(Permission.AdjustStock)]
public sealed record CancelCountCommand(Guid Id) : CountCommand(Id);
