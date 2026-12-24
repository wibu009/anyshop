using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Payments.Application.Gateways.GetGateways;

[OwnerOnly]
public sealed record GetGatewaysQuery : IQuery<GatewaysResponse>;

/// <param name="CanKeepSecrets">False if the server has no key for secrets.</param>
public sealed record GatewaysResponse(bool CanKeepSecrets, IReadOnlyList<GatewayResponse> Gateways);

/// <param name="NotifyUrl">What to enter in the portal of the gateway, so its messages arrive.</param>
public sealed record GatewayResponse(
    string Key, string Name, string Description, bool TakesCurrency, IReadOnlyList<GatewayFieldResponse> Fields, IReadOnlyList<GatewayEnvironment> Environments,
    Uri NotifyUrl, GatewaySetupResponse? Setup);

public sealed record GatewayFieldResponse(string Key, string Name, string Description, int MaxLength, bool IsSecret);

/// <summary>What is saved. Secrets are not in it, not even in part.</summary>
public sealed record GatewaySetupResponse(
    string Environment, IReadOnlyDictionary<string, string> Values, DateTimeOffset CreatedAt, DateTimeOffset? TestedAt, bool IsEnabled);
