using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Storefront.Application.Front.GetFront;

[Public]
public sealed record GetFrontQuery : IQuery<FrontResponse>;
