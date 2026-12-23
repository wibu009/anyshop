using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.Counts.GetCount;

[Requires(Permission.AdjustStock)]
public sealed record GetCountQuery(Guid Id) : IQuery<CountResponse>;
