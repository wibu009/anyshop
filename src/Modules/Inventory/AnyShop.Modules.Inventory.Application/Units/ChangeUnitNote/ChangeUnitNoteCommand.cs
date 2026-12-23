using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.Units.ChangeUnitNote;

/// <summary>Describes one piece, for example "small scratch".</summary>
[Requires(Permission.ManageProducts)]
public sealed record ChangeUnitNoteCommand(Guid Id, string? Note) : ICommand<UnitResponse>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"stock-unit:{Id}";
}
