using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Payments.Application.Gateways.ChangeGateway;

/// <summary>Enters or removes the keys of a payment gateway. They decide where the money of the customers goes.</summary>
/// <param name="Values">Null removes the keys.</param>
[OwnerOnly]
[Confirmed(PasskeyOnly = true)]
[PausedInEmergency]
public sealed record ChangeGatewayCommand(string Gateway, GatewayEnvironment? Environment, Dictionary<string, string?>? Values)
    : ICommand<SensitiveOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => "account-security";
}
