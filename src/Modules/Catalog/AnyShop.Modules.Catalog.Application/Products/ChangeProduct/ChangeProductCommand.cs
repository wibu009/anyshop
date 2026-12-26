using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Catalog.Application.Products.ChangeProduct;

/// <summary>Changes what customers see. Orders keep the name that they were sold with (rule 5.6).</summary>
/// <param name="PreorderMost">How many of each variant customers can order before the goods are there. Empty for none.</param>
/// <param name="ExpectedOn">When those should come.</param>
/// <param name="ImageIds">Pictures from the media library, the main one first.</param>
[Requires(Permission.ManageProducts)]
public sealed record ChangeProductCommand(Guid Id, string? Name, string? Description, bool IsOnline, List<Guid>? ImageIds, Guid? CategoryId = null,
    decimal? PreorderMost = null, DateOnly? ExpectedOn = null)
    : ICommand<ProductResponse>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"product:{Id}";
}
