namespace AnyShop.Modules.Inventory.Application.Counts.CancelCount;

public sealed record CancelCountCommand(Guid Id) : CountCommand(Id);
