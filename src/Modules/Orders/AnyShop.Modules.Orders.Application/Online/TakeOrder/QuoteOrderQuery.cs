using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Application.Online.QuoteCart;
using AnyShop.Modules.Orders.Application.Rules;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Pricing;

namespace AnyShop.Modules.Orders.Application.Online.TakeOrder;

/// <summary>What an order costs that somebody of the shop is writing down. Saves and reserves nothing.</summary>
[Requires(Permission.ManageOnlineOrders)]
public sealed record QuoteOrderQuery(List<CartLine>? Lines, DeliveryMethod? Delivery, string? Ward = null, string? Province = null, Discount? Discount = null, string? Code = null, string? Phone = null)
    : IQuery<CartResponse>;

internal sealed class QuoteOrderQueryValidator(Currency currency) : IValidator<QuoteOrderQuery>
{
    public void Validate(QuoteOrderQuery query, InputChecks checks)
    {
        CartLine.Validate(query.Lines, checks);
        CouponAsk.Check(checks, query.Code);
        Domain.Pricing.Discount.Check(checks, query.Discount, "discount", currency);
    }
}

internal sealed class QuoteOrderQueryHandler(CartQuoter quoter, ICurrentActor currentActor) : IQueryHandler<QuoteOrderQuery, CartResponse>
{
    public Task<Result<CartResponse>> HandleAsync(QuoteOrderQuery query, CancellationToken ct) =>
        quoter.QuoteAsync(new QuoteCartQuery(query.Lines, query.Delivery, query.Ward, query.Province, $"staff:{currentActor.Get().Id}", query.Code), new StaffSale(query.Discount, OrderContact.KeyOf(query.Phone ?? "")), ct, query.Phone);
}
