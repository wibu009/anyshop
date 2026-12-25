using AnyShop.Common.Application.Outbox;
using AnyShop.Common.Application.Secrets;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Accounting.Domain.Invoices;

namespace AnyShop.Modules.Accounting.Application.Invoices;

/// <summary>Writes the invoices of an order. The caller holds the lock of the order, and the provider hears about it after the transaction.</summary>
internal sealed class InvoiceDesk(IInvoiceRepository invoices, ISoldGoods goods, IOutbox outbox, TimeProvider clock)
{
    /// <summary>
    /// The first invoice of an order. It has the ID of the order, so a shop that was restored from a backup does not get a second
    /// one from the provider either.
    /// </summary>
    public async Task<Result<Invoice>> WriteAsync(Guid orderId, InvoiceBuyer buyer, Actor actor, CancellationToken ct)
    {
        if (await invoices.FindAccountAsync(ct) is not { } account)
        {
            return InvoiceErrors.NotConnected;
        }

        var content = await ReadAsync(orderId, buyer, ct);
        if (!content.IsSuccess)
        {
            return content.Error;
        }

        var all = await invoices.ListAsync(orderId, ct);
        if (CurrentOf(all) is { } current)
        {
            // The answer to the first request got lost. The email address is gone as soon as the invoice is issued.
            return current.Kind == InvoiceKind.Original && current.Content.Buyer with { Email = null } == buyer with { Email = null } ? current : InvoiceErrors.Exists;
        }

        var (sold, written) = content.Value;
        return Send(Invoice.For(all.Count == 0 ? orderId : Guid.CreateVersion7(), account.Id, orderId, sold.Number, written, sold.ReturnIds, actor, clock.GetUtcNow()));
    }

    /// <summary>What an invoice for this order has on it now.</summary>
    public async Task<Result<(SoldOrder Sold, InvoiceContent Content)>> ReadAsync(Guid orderId, InvoiceBuyer buyer, CancellationToken ct)
    {
        if (await goods.FindOrderAsync(orderId, ct) is not { } sold)
        {
            return InvoiceErrors.UnknownOrder;
        }

        if (sold.HandedOverAt is null)
        {
            return InvoiceErrors.GoodsStillHere;
        }

        return sold.Lines.Count == 0 ? InvoiceErrors.NothingLeft : (sold, new InvoiceContent(buyer, LinesOf(sold)));
    }

    /// <summary>Tries an invoice again that the provider refused.</summary>
    /// <param name="buyer">Null to keep the buyer.</param>
    public async Task<Result> AgainAsync(Invoice invoice, InvoiceBuyer? buyer, CancellationToken ct)
    {
        if (invoice.TriedAt is not null)
        {
            // The provider may have it already, and with what was on it then.
            if (buyer is not null && buyer != invoice.Content.Buyer)
            {
                return InvoiceErrors.MayExist;
            }

            invoice.Again(invoice.Content, invoice.CoveredReturnIds);
        }
        else if (invoice.Kind == InvoiceKind.Original)
        {
            // Something may have come back since.
            var now = await ReadAsync(invoice.OrderId, buyer ?? invoice.Content.Buyer, ct);
            if (!now.IsSuccess)
            {
                return now.Error;
            }

            invoice.Again(now.Value.Content, now.Value.Sold.ReturnIds);
        }
        else
        {
            // An adjustment has the buyer of the invoice that it belongs to.
            invoice.Again(invoice.Kind == InvoiceKind.Replacement && buyer is not null ? invoice.Content with { Buyer = buyer } : invoice.Content, invoice.CoveredReturnIds);
        }

        outbox.Add(InvoiceWork.Issue, invoice.Id);
        return Result.Success;
    }

    public Invoice Send(Invoice invoice)
    {
        invoices.Add(invoice);
        outbox.Add(InvoiceWork.Issue, invoice.Id);
        return invoice;
    }

    public static IReadOnlyList<InvoiceLine> LinesOf(SoldOrder sold) => [.. sold.Lines.Select(l => new InvoiceLine(l.Name, l.Sku, l.Quantity, l.Net, l.TaxRate, l.Tax, l.Unit))];

    /// <summary>The invoice that counts: the last one that replaced another, or the first one.</summary>
    /// <param name="all">The oldest first.</param>
    public static Invoice? CurrentOf(IReadOnlyList<Invoice> all) => all.LastOrDefault(i => i.Kind != InvoiceKind.Adjustment && i.Status != InvoiceStatus.Dropped);
}

/// <summary>Opens the password of the connected account. Nothing else in the application sees it.</summary>
internal sealed class InvoiceAccounts(IEnumerable<IInvoiceProvider> providers, ISecretBox secrets)
{
    public IEnumerable<IInvoiceProvider> All => providers;

    public IInvoiceProvider? Find(string? key) => providers.SingleOrDefault(p => p.Info.Key == key);

    /// <returns>Null if somebody disconnected it, or if the server has another key now.</returns>
    public ProviderAccount? Open(InvoiceAccount account) => account.RemovedAt is null && secrets.Open(InvoiceWork.PurposeOf(account.Id), account.Secret) is { } password
        ? new ProviderAccount(Enum.Parse<ProviderEnvironment>(account.Environment), account.UserName, password) : null;
}

internal sealed class InvoiceSignals(IOutbox outbox, IInvoiceRepository invoices) : IInvoices
{
    public void Sold(Guid orderId) => outbox.Add(InvoiceWork.Sale, orderId);

    public void CameBack(Guid returnId) => outbox.Add(InvoiceWork.Return, returnId);

    public async Task<bool> NeedsBuyerAsync(Guid orderId, CancellationToken ct) =>
        (await invoices.ListAsync(orderId, ct)).Any(i => i.Status is InvoiceStatus.Waiting or InvoiceStatus.Refused && i.Content.Buyer.IsPersonal);
}
