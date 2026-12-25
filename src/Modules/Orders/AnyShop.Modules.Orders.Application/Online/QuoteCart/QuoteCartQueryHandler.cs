using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Application.Online.QuoteCart;

internal sealed class QuoteCartQueryHandler(CartQuoter quoter) : IQueryHandler<QuoteCartQuery, CartResponse>
{
    public Task<Result<CartResponse>> HandleAsync(QuoteCartQuery query, CancellationToken ct) => quoter.QuoteAsync(query, null, ct);
}
