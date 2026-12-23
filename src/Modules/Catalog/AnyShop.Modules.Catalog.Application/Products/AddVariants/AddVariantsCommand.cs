using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Catalog.Application.Products.AddVariants;

/// <summary>Adds every combination of the given option values that the product does not have yet.</summary>
[Requires(Permission.ManageProducts)]
public sealed record AddVariantsCommand(Guid ProductId, Dictionary<string, List<string>>? Options, decimal? Price)
    : ICommand<ProductResponse>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"product:{ProductId}";
}
