using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Payments.Contracts;
using AnyShop.Modules.Payments.Domain.Gateways;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Application.Gateways.TestGateway;

internal sealed class TestGatewayCommandHandler(IGatewayRepository gateways, GatewayPayments payments, GatewayRules rules, TimeProvider clock)
    : ICommandHandler<TestGatewayCommand, Uri>
{
    /// <summary>About the smallest amount that gateways take.</summary>
    private const decimal Amount = 10_000;
    private static readonly TimeSpan Time = TimeSpan.FromMinutes(15);

    public async Task<Result<Uri>> HandleAsync(TestGatewayCommand command, CancellationToken ct)
    {
        if (await gateways.FindCurrentSetupAsync(command.Gateway, ct) is not { } setup)
        {
            return GatewayErrors.NotSetUp;
        }

        var id = await payments.StartAsync(setup, orderId: null, Amount, clock.GetUtcNow() + Time, ct);
        return await payments.OpenAsync(id, "Test payment", new Uri(rules.WebUrl, "/paid/test"), command.Ip, ct);
    }
}

internal sealed class CheckGatewayTestCommandHandler(IGatewayRepository gateways, GatewayPayments payments, IReadDb db, IUnitOfWork unitOfWork)
    : ICommandHandler<CheckGatewayTestCommand, TestOutcome>
{
    public async Task<Result<TestOutcome>> HandleAsync(CheckGatewayTestCommand command, CancellationToken ct)
    {
        if (await gateways.FindCurrentSetupAsync(command.Gateway, ct) is not { } setup)
        {
            return GatewayErrors.NotSetUp;
        }

        var last = await db.Query<GatewayPayment>().Where(p => p.SetupId == setup.Id && p.OrderId == null).OrderByDescending(p => p.StartedAt).FirstOrDefaultAsync(ct);
        if (last is null)
        {
            return new TestOutcome(IsPassed: false, Problem: null);
        }

        if (last.Status == GatewayPaymentStatus.Open && await payments.AskAsync(last.Id, ct) is { } news)
        {
            await unitOfWork.InTransactionAsync<bool>($"gateway:{last.Id}", async () => await payments.RecordAsync(news, ct), ct);
            last = await db.Query<GatewayPayment>().SingleAsync(p => p.Id == last.Id, ct);
        }

        return new TestOutcome(last.Status == GatewayPaymentStatus.Paid, last.Status == GatewayPaymentStatus.Paid ? null : last.Detail);
    }
}
