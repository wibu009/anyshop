using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Payments.Domain.Gateways;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Infrastructure.Gateways;

internal sealed class GatewayRepository(AnyShopDbContext db) : IGatewayRepository
{
    public Task<GatewaySetup?> FindCurrentSetupAsync(string gateway, CancellationToken ct) =>
        db.Set<GatewaySetup>().SingleOrDefaultAsync(s => s.Gateway == gateway && s.IsCurrent, ct);

    public Task<GatewaySetup?> FindEnabledSetupAsync(CancellationToken ct) => db.Set<GatewaySetup>().SingleOrDefaultAsync(s => s.IsEnabled, ct);

    public Task<GatewaySetup> GetSetupAsync(Guid id, CancellationToken ct) => db.Set<GatewaySetup>().SingleAsync(s => s.Id == id, ct);

    public async Task<IReadOnlyList<GatewaySetup>> GetSetupsWithSecretsAsync(string gateway, CancellationToken ct) =>
        await db.Set<GatewaySetup>().Where(s => s.Gateway == gateway && s.Secrets != null).ToListAsync(ct);

    public Task<GatewayPayment?> LockPaymentAsync(Guid id, CancellationToken ct) => LockAsync<GatewayPayment>(id, ct);

    public Task<GatewayRefund?> LockRefundAsync(Guid id, CancellationToken ct) => LockAsync<GatewayRefund>(id, ct);

    public void Add(GatewaySetup setup) => db.Add(setup);

    public void Add(GatewayPayment payment) => db.Add(payment);

    public void Add(GatewayRefund refund) => db.Add(refund);

    private async Task<T?> LockAsync<T>(Guid id, CancellationToken ct)
        where T : class
    {
        await db.LockRowsAsync<T>([id], ct);
        if (await db.Set<T>().FindAsync([id], ct) is not { } row)
        {
            return null;
        }

        await db.Entry(row).ReloadAsync(ct);
        return row;
    }
}
