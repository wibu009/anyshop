using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Catalog.Application.Products.ArchiveVariant;

/// <param name="IsArchived">False brings the variant back.</param>
[Requires(Permission.ManageProducts)]
public sealed record ArchiveVariantCommand(Guid VariantId, bool IsArchived) : ICommand<VariantResponse>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"variant:{VariantId}";
}
