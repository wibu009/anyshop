using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.Counts.GetCount;

public sealed record GetCountQuery(Guid Id) : IQuery<CountResponse>;
