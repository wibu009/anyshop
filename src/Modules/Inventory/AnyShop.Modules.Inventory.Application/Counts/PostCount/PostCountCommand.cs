using AnyShop.Common.Application.Access;

namespace AnyShop.Modules.Inventory.Application.Counts.PostCount;

/// <summary>Puts the differences into the ledger. Lines that nobody counted change nothing.</summary>
[Requires(Permission.AdjustStock)]
public sealed record PostCountCommand(Guid Id) : CountCommand(Id);
