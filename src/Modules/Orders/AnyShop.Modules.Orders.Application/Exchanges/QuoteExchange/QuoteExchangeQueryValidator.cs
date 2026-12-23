using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Application.CounterSales;
using AnyShop.Modules.Orders.Application.Returns;

namespace AnyShop.Modules.Orders.Application.Exchanges.QuoteExchange;

internal sealed class QuoteExchangeQueryValidator(Currency currency) : IValidator<QuoteExchangeQuery>
{
    public void Validate(QuoteExchangeQuery query, InputChecks checks)
    {
        ReturnLineInput.Validate(query.ReturnedLines, "returnedLines", checks);
        SaleContent.Validate(query.Lines, query.Discount, discountReason: null, currency, checks);
    }
}
