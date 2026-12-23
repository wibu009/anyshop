using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Catalog.Application.Products.ChangeBarcode;

/// <param name="Barcode">Empty to remove it.</param>
public sealed record ChangeBarcodeCommand(Guid VariantId, string? Barcode) : ICommand<VariantResponse>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"variant:{VariantId}";
}
