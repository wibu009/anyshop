using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Storefront.Application.Front.GetFrontPage;

[Public]
public sealed record GetFrontPageQuery(string Key) : IQuery<FrontPageResponse>;
