using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.Units.DescribeUnit;

/// <summary>Gives one piece its own price or a note, such as "small scratch".</summary>
/// <param name="Price">Empty to use the price of the product.</param>
public sealed record DescribeUnitCommand(Guid Id, decimal? Price, string? Note) : ICommand<UnitResponse>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"stock-unit:{Id}";
}
