using AnyShop.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Payments;

public sealed record PaymentInfo(Guid Id, string Method, decimal Amount, DateTimeOffset CreatedAt);

/// <summary>What other modules may use from payments.</summary>
public interface IPayments
{
    Task RecordCashPaymentAsync(Guid orderId, decimal amount, CancellationToken ct);
    Task<IReadOnlyList<PaymentInfo>> GetPaymentsAsync(Guid orderId, CancellationToken ct);
}

internal sealed class PaymentService(AnyShopDbContext db, TimeProvider clock) : IPayments
{
    public async Task RecordCashPaymentAsync(Guid orderId, decimal amount, CancellationToken ct)
    {
        db.RequireTransaction();
        db.Add(new Payment
        {
            Id = Guid.CreateVersion7(), OrderId = orderId, Method = PaymentMethod.Cash,
            Amount = amount, CreatedAt = clock.GetUtcNow(),
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<PaymentInfo>> GetPaymentsAsync(Guid orderId, CancellationToken ct) =>
        await db.Set<Payment>().Where(p => p.OrderId == orderId).OrderBy(p => p.CreatedAt)
            .Select(p => new PaymentInfo(p.Id, p.Method.ToString(), p.Amount, p.CreatedAt)).ToListAsync(ct);
}

public static class PaymentsModule
{
    public static IServiceCollection AddPayments(this IServiceCollection services) =>
        services.AddScoped<IPayments, PaymentService>();
}
