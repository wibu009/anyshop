using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Application.CounterSales.QuoteSale;

internal sealed class QuoteSaleQueryValidator : IValidator<QuoteSaleQuery>
{
    public void Validate(QuoteSaleQuery query, InputChecks checks) => SaleLines.Validate(query.Lines, checks);
}
