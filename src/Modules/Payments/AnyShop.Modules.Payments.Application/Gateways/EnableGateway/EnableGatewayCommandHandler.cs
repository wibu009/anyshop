using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Payments.Domain.Gateways;

namespace AnyShop.Modules.Payments.Application.Gateways.EnableGateway;

internal sealed class EnableGatewayCommandHandler(IGatewayRepository gateways, IUnitOfWork unitOfWork, IAuditLog audit) : ICommandHandler<EnableGatewayCommand, string>
{
    public async Task<Result<string>> HandleAsync(EnableGatewayCommand command, CancellationToken ct)
    {
        if (await gateways.FindCurrentSetupAsync(command.Gateway, ct) is not { } setup)
        {
            return GatewayErrors.NotSetUp;
        }

        if (setup.TestedAt is null)
        {
            return GatewayErrors.NotTested;
        }

        // Customers pay with one gateway.
        (await gateways.FindEnabledSetupAsync(ct))?.Enable(false);
        await unitOfWork.SaveChangesAsync(ct);
        setup.Enable(true);
        audit.Record(new AuditEvent("gateway.enabled", "PaymentGateway", setup.Id.ToString(), $"Customers can pay with {setup.Gateway}"));
        return setup.Gateway;
    }
}

internal sealed class DisableGatewayCommandHandler(IGatewayRepository gateways, IAuditLog audit) : ICommandHandler<DisableGatewayCommand, string>
{
    public async Task<Result<string>> HandleAsync(DisableGatewayCommand command, CancellationToken ct)
    {
        if (await gateways.FindEnabledSetupAsync(ct) is not { } setup || setup.Gateway != command.Gateway)
        {
            return await gateways.FindCurrentSetupAsync(command.Gateway, ct) is null ? GatewayErrors.NotSetUp : command.Gateway;
        }

        setup.Enable(false);
        audit.Record(new AuditEvent("gateway.disabled", "PaymentGateway", setup.Id.ToString(), $"Customers can no longer pay with {setup.Gateway}"));
        return setup.Gateway;
    }
}
