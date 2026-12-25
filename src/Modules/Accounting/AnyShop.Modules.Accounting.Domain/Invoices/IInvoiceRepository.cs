namespace AnyShop.Modules.Accounting.Domain.Invoices;

public interface IInvoiceRepository
{
    Task<Invoice?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>Everything that was ever written for an order, the oldest first.</summary>
    Task<IReadOnlyList<Invoice>> ListAsync(Guid orderId, CancellationToken ct);

    /// <returns>The account that new invoices use.</returns>
    Task<InvoiceAccount?> FindAccountAsync(CancellationToken ct);
    void Add(Invoice invoice);
    void Add(InvoiceAccount account);
}
