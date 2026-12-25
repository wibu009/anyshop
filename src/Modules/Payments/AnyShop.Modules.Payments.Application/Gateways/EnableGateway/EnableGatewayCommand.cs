using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Payments.Application.Gateways.EnableGateway;

/// <summary>Lets customers pay with a gateway. Its keys have already waited, and a test payment has worked.</summary>
[OwnerOnly]
[Confirmed(PasskeyOnly = true)]
[PausedInEmergency]
public sealed record EnableGatewayCommand(string Gateway) : ICommand<string>, ITransactionalCommand
{
    /// <summary>The same as for new keys, so nobody turns on a setup that is being replaced.</summary>
    string ITransactionalCommand.LockKey => "account-security";
}

/// <summary>Turning it off only takes something away, so it works at once and without a passkey (docs/SECURITY.md).</summary>
[OwnerOnly]
public sealed record DisableGatewayCommand(string Gateway) : ICommand<string>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => "account-security";
}
