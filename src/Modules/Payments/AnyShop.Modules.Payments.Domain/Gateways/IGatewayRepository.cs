namespace AnyShop.Modules.Payments.Domain.Gateways;

public interface IGatewayRepository
{
    Task<GatewaySetup?> FindCurrentSetupAsync(string gateway, CancellationToken ct);
    Task<GatewaySetup?> FindEnabledSetupAsync(CancellationToken ct);
    Task<GatewaySetup> GetSetupAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<GatewaySetup>> GetSetupsWithSecretsAsync(string gateway, CancellationToken ct);

    /// <summary>Reads the row again, because it may have changed while this waited for the order.</summary>
    Task<GatewayPayment?> LockPaymentAsync(Guid id, CancellationToken ct);
    Task<GatewayRefund?> LockRefundAsync(Guid id, CancellationToken ct);
    void Add(GatewaySetup setup);
    void Add(GatewayPayment payment);
    void Add(GatewayRefund refund);
}
