using System.Text.Json;
using AnyShop.Common.Application.Data;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Payments.Domain.Gateways;

namespace AnyShop.Modules.Payments.Application.Gateways;

/// <param name="Secrets">Encrypted. Null removes the setup.</param>
internal sealed record NewGatewaySetup(string Gateway, string? Environment, string? Values, string? Secrets);

/// <summary>New keys start like a new gateway: not tested and not in use.</summary>
internal sealed class GatewaySetupChange(IGatewayRepository gateways, IUnitOfWork unitOfWork, TimeProvider clock) : ISensitiveSetting
{
    public string Kind => "PaymentGateway";

    public async Task ApplyAsync(string content, CancellationToken ct)
    {
        var change = JsonSerializer.Deserialize<NewGatewaySetup>(content, JsonSerializerOptions.Web)!;
        if (change.Secrets is null)
        {
            // Old keys as well, because the owner wants them gone.
            foreach (var setup in await gateways.GetSetupsWithSecretsAsync(change.Gateway, ct))
            {
                setup.Remove();
            }

            return;
        }

        (await gateways.FindCurrentSetupAsync(change.Gateway, ct))?.Replace();
        // First, because only one setup of a gateway can be the current one.
        await unitOfWork.SaveChangesAsync(ct);
        gateways.Add(GatewaySetup.Create(change.Gateway, change.Environment!, change.Values!, change.Secrets, clock.GetUtcNow()));
    }
}
