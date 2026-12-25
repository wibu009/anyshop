using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Catalog.Application.Products.ChangeWeight;

/// <param name="Weight">Grams of one piece with its box. Empty if nobody knows it.</param>
[Requires(Permission.ManageProducts)]
public sealed record ChangeWeightCommand(Guid VariantId, int? Weight) : ICommand<VariantResponse>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"variant:{VariantId}";
}
