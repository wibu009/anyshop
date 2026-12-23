using System.Text.Json;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Catalog.Application.Products.CreateProduct;

public sealed record CreateProductCommand(
    Guid ProductTypeId, string? Name, Dictionary<string, JsonElement>? Attributes, string? Sku, decimal? Price)
    : ICommand<ProductResponse>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"sku:{Sku?.Trim().ToUpperInvariant()}";
}
