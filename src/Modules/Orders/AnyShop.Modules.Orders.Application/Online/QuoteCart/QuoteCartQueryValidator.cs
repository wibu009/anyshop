using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Application.Rules;

namespace AnyShop.Modules.Orders.Application.Online.QuoteCart;

internal sealed class QuoteCartQueryValidator : IValidator<QuoteCartQuery>
{
    public void Validate(QuoteCartQuery query, InputChecks checks)
    {
        CartLine.Validate(query.Lines, checks);
        CouponAsk.Check(checks, query.Code);
    }
}
