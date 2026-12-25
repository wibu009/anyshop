using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using System.Text.Json;

namespace AnyShop.Modules.Catalog.Application.Products.CreateProduct;

/// <param name="Options">The values of each option by its key. Every combination becomes a variant.</param>
/// <param name="Barcode">Only for a product with one variant.</param>
[Requires(Permission.ManageProducts)]
public sealed record CreateProductCommand(
    Guid ProductTypeId, string? Name, Dictionary<string, JsonElement>? Attributes, Dictionary<string, List<string>>? Options, string? Sku,
    string? Barcode, decimal? Price, Guid? CategoryId = null) : ICommand<ProductResponse>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"sku:{Sku?.Trim().ToUpperInvariant()}";
}
