using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Application.Returns.QuoteReturn;

/// <summary>What the customer gets back for these goods.</summary>
[Requires(Permission.TakeReturns)]
public sealed record QuoteReturnQuery(Guid OrderId, List<ReturnLineInput>? Lines) : IQuery<ReturnQuoteResponse>;

public sealed record ReturnQuoteResponse(string Currency, decimal Amount);
