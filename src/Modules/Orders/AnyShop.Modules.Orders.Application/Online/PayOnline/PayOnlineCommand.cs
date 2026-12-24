using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Online.PayOnline;

/// <summary>The customer starts to pay. The answer is the address of the gateway where it goes on.</summary>
/// <param name="Token">The secret from the customer's link.</param>
/// <param name="Ip">Gateways ask for the address of whoever pays.</param>
[Public]
public sealed record PayOnlineCommand(string? Token, string Ip) : ICommand<Uri>;

/// <summary>The customer came back from the gateway. That proves nothing, so the shop asks the gateway itself.</summary>
[Public]
public sealed record CheckPaymentCommand(string? Token) : ICommand<string>;
