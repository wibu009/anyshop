using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.Stock.GetStockMovements;

/// <param name="Before">The last movement of the previous page; the next page continues after it.</param>
[Requires(Permission.ViewLedger)]
public sealed record GetStockMovementsQuery(Guid? VariantId, long? Before) : IQuery<IReadOnlyList<MovementResponse>>;
