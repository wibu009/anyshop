using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Payments.Application.Gateways.TestGateway;

/// <summary>Starts a small payment without an order. With live keys, it moves real money to the shop.</summary>
/// <param name="Ip">Of the person who pays. Gateways ask for it.</param>
[OwnerOnly]
public sealed record TestGatewayCommand(string Gateway, string Ip) : ICommand<Uri>;

/// <summary>Asks the gateway about the last test, in case its message did not arrive.</summary>
[OwnerOnly]
public sealed record CheckGatewayTestCommand(string Gateway) : ICommand<TestOutcome>;

/// <param name="Problem">Why the test did not work, if the gateway said so.</param>
public sealed record TestOutcome(bool IsPassed, string? Problem);
