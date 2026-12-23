using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Application.Returns.QuoteReturn;

internal sealed class QuoteReturnQueryValidator : IValidator<QuoteReturnQuery>
{
    public void Validate(QuoteReturnQuery query, InputChecks checks) => ReturnLineInput.Validate(query.Lines, "lines", checks);
}
