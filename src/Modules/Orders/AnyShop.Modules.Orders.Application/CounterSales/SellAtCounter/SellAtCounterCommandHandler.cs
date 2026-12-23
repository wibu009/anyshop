using AnyShop.Common.Application;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.CounterSales.SellAtCounter;

/// <summary>Saves the order, its payment and its stock movements together, or nothing at all.</summary>
internal sealed class SellAtCounterCommandHandler(
    IOrderRepository orders, ICatalog catalog, IInventory inventory, IPayments payments, IUnitOfWork unitOfWork,
    ICurrentActor currentActor, Currency currency, TimeProvider clock) : ICommandHandler<SellAtCounterCommand, SaveOutcome>
{
    public async Task<Result<SaveOutcome>> HandleAsync(SellAtCounterCommand command, CancellationToken ct)
    {
        var fingerprint = RequestFingerprint.Of(
            new { command.LocationId, Lines = command.Lines!.OrderBy(l => l.VariantId), command.ExpectedTotal });
        if (await orders.FindAsync(command.Id, ct) is { } existing)
        {
            return RequestFingerprint.Compare(existing.Fingerprint, fingerprint);
        }

        var location = await inventory.CheckLocationAsync(command.LocationId, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        var variants = await catalog.LockVariantsAsync([.. command.Lines!.Select(l => l.VariantId)], ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        var order = Order.SellAtCounter(
            command.Id, await orders.NextNumberAsync(ct), command.LocationId, currency,
            SaleLines.Price(command.Lines!, variants.Value, currency), currentActor.Get(), fingerprint, clock.GetUtcNow());
        if (order.Total != command.ExpectedTotal)
        {
            return OrderErrors.TotalChanged(order.Total, command.ExpectedTotal!.Value, currency.Code);
        }

        orders.Add(order);
        await unitOfWork.SaveChangesAsync(ct);

        var issued = await inventory.IssueForSaleAsync(order.Id, order.LocationId,
            [.. order.Lines.Select(l => new StockLine(variants.Value[l.VariantId], l.Quantity, l.UnitCost))], ct);
        if (!issued.IsSuccess)
        {
            return issued.Error;
        }

        var balance = await payments.RecordCashPaymentAsync(order.Id, order.Total, ct);
        order.UpdatePaymentStatus(balance.Paid, balance.Refunded);
        return SaveOutcome.Created;
    }
}
