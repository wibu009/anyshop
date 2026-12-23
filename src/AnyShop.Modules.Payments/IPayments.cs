using AnyShop.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Payments;

public sealed record PaymentInfo(Guid Id, string Method, decimal Amount, DateTimeOffset CreatedAt, Actor Actor);
public sealed record RefundInfo(Guid Id, Guid? ReturnId, string Method, decimal Amount, DateTimeOffset CreatedAt, Actor Actor);
public sealed record OrderMoney(IReadOnlyList<PaymentInfo> Payments, IReadOnlyList<RefundInfo> Refunds)
{
    public decimal Paid => Payments.Sum(p => p.Amount);
    public decimal Refunded => Refunds.Sum(r => r.Amount);
}

/// <summary>What other modules may use from payments.</summary>
public interface IPayments
{
    Task RecordCashPaymentAsync(Guid orderId, decimal amount, CancellationToken ct);

    /// <summary>Records a cash refund, or fails if refunds would exceed the money received (rule 6.5).</summary>
    Task RefundCashAsync(Guid orderId, Guid? returnId, decimal amount, CancellationToken ct);

    Task<OrderMoney> GetMoneyAsync(Guid orderId, CancellationToken ct);
}

internal sealed class PaymentService(AnyShopDbContext db, ICurrentActor currentActor, TimeProvider clock) : IPayments
{
    public async Task RecordCashPaymentAsync(Guid orderId, decimal amount, CancellationToken ct)
    {
        db.RequireTransaction();
        db.Add(new Payment
        {
            Id = Guid.CreateVersion7(), OrderId = orderId, Method = PaymentMethod.Cash,
            Amount = amount, CreatedAt = clock.GetUtcNow(), Actor = currentActor.Get(),
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task RefundCashAsync(Guid orderId, Guid? returnId, decimal amount, CancellationToken ct)
    {
        db.RequireTransaction();
        ArgumentOutOfRangeException.ThrowIfNegative(amount);

        // Two refunds of one order take turns here, so the second one sees the first.
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM payments WHERE order_id = {orderId} ORDER BY id FOR UPDATE", ct);
        var money = await GetMoneyAsync(orderId, ct);
        if (money.Refunded + amount > money.Paid)
        {
            throw new RuleException("refund_too_large", "This refund is more than the money that is left from the order's payments.");
        }

        db.Add(new Refund
        {
            Id = Guid.CreateVersion7(), OrderId = orderId, ReturnId = returnId, Method = PaymentMethod.Cash,
            Amount = amount, CreatedAt = clock.GetUtcNow(), Actor = currentActor.Get(),
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task<OrderMoney> GetMoneyAsync(Guid orderId, CancellationToken ct)
    {
        var payments = await db.Set<Payment>().AsNoTracking().Where(p => p.OrderId == orderId).OrderBy(p => p.Id).ToListAsync(ct);
        var refunds = await db.Set<Refund>().AsNoTracking().Where(r => r.OrderId == orderId).OrderBy(r => r.Id).ToListAsync(ct);
        return new OrderMoney(
            [.. payments.Select(p => new PaymentInfo(p.Id, p.Method.ToString(), p.Amount, p.CreatedAt, p.Actor))],
            [.. refunds.Select(r => new RefundInfo(r.Id, r.ReturnId, r.Method.ToString(), r.Amount, r.CreatedAt, r.Actor))]);
    }
}

public static class PaymentsModule
{
    public static IServiceCollection AddPayments(this IServiceCollection services) =>
        services.AddScoped<IPayments, PaymentService>();
}
