using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Online.ReceiveGatewayMessage;

/// <summary>A message that claims to come from a payment gateway. Its signature decides, not who sent it.</summary>
/// <returns>What the gateway wants to hear, or null if there is no such gateway.</returns>
[Public]
public sealed record ReceiveGatewayMessageCommand(string Gateway, IReadOnlyDictionary<string, string> Message)
    : ICommand<IReadOnlyDictionary<string, string>?>;
