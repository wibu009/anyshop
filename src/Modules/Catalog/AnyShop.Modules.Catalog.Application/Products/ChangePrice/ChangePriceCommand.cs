using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Catalog.Application.Products.ChangePrice;

[Requires(Permission.ManageProducts)]
[PausedInEmergency(ExceptOwner = true)]
public sealed record ChangePriceCommand(Guid VariantId, decimal? Price) : ICommand<VariantResponse>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"variant:{VariantId}";
}
