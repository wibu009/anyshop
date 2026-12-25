using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.Units.ChangeUnitPrice;

/// <summary>Gives one piece its own price, such as a used phone (rule 2.3).</summary>
/// <param name="Price">Empty to use the price of the product.</param>
[Requires(Permission.ManageProducts)]
[PausedInEmergency]
public sealed record ChangeUnitPriceCommand(Guid Id, decimal? Price) : ICommand<UnitResponse>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"stock-unit:{Id}";
}
