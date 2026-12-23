using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Catalog.Application.Products.ChangePrice;

public sealed record ChangePriceCommand(Guid VariantId, decimal? Price) : ICommand<VariantResponse>;
