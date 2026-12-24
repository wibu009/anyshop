using System.Text.Json;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Application.Secrets;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Payments.Domain.Gateways;

namespace AnyShop.Modules.Payments.Application.Gateways.ChangeGateway;

internal sealed class ChangeGatewayCommandHandler(
    GatewayAccounts accounts, GatewayRules rules, ISecretBox secrets, ISensitiveSettings settings, Currency currency)
    : ICommandHandler<ChangeGatewayCommand, SensitiveOutcome>
{
    private const string Kind = "PaymentGateway";

    public async Task<Result<SensitiveOutcome>> HandleAsync(ChangeGatewayCommand command, CancellationToken ct)
    {
        if (accounts.Find(command.Gateway) is not { } gateway)
        {
            return GatewayErrors.Unknown;
        }

        var info = gateway.Info;
        if (command.Values is null)
        {
            // Without keys, nobody can steal anything.
            return await settings.RequestAsync(Kind, $"Remove the keys of the payment gateway {info.Name}", new NewGatewaySetup(info.Key, null, null, null),
                isStricter: true, ct);
        }

        if (!secrets.IsReady)
        {
            return GatewayErrors.NoKey;
        }

        if (!info.Currencies.Contains(currency.Code))
        {
            return GatewayErrors.WrongCurrency(info.Name, currency.Code);
        }

        var checks = new InputChecks();
        checks.That(command.Environment is { } e && rules.Environments.Contains(e), "environment", "Choose where the gateway runs.");
        var values = info.Fields.ToDictionary(f => f.Key, f => checks.Text(command.Values.GetValueOrDefault(f.Key), $"values.{f.Key}", $"The {f.Name.ToLowerInvariant()}", f.MaxLength));
        checks.That(command.Values.Keys.All(values.ContainsKey), "values", $"{info.Name} has no such field.");
        if (checks.Error is { } error)
        {
            return error;
        }

        var isSecret = info.Fields.ToDictionary(f => f.Key, f => f.IsSecret);
        var open = values.Where(v => !isSecret[v.Key]).ToDictionary();
        // The message to the owner shows whose account it is, and never a secret.
        return await settings.RequestAsync(Kind,
            $"Take payments with {info.Name} ({command.Environment}) on the account {string.Join(", ", open.Values)}",
            new NewGatewaySetup(info.Key, command.Environment.ToString(), JsonSerializer.Serialize(open), accounts.Close(info.Key, values.Where(v => isSecret[v.Key]).ToDictionary())),
            isStricter: false, ct);
    }
}
