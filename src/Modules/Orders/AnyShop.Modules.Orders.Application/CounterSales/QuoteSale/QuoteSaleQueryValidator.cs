using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Application.CounterSales.QuoteSale;

internal sealed class QuoteSaleQueryValidator(Currency currency) : IValidator<QuoteSaleQuery>
{
    public void Validate(QuoteSaleQuery query, InputChecks checks) =>
        SaleContent.Validate(query.Lines, query.Discount, discountReason: null, currency, checks);
}
