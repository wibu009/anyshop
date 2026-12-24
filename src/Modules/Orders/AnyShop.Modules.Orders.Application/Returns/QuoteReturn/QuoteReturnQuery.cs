using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Application.Returns.QuoteReturn;

/// <summary>What the customer gets back for these goods.</summary>
[Requires(Permission.TakeReturns)]
public sealed record QuoteReturnQuery(Guid OrderId, List<ReturnLineInput>? Lines) : IQuery<ReturnQuoteResponse>;

/// <param name="LessDue">What the customer has to pay less for this order, because the goods come back.</param>
public sealed record ReturnQuoteResponse(string Currency, decimal Amount, decimal LessDue);
