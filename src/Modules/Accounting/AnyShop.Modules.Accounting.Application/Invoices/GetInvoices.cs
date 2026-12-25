using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Accounting.Application.Expenses;
using AnyShop.Modules.Accounting.Domain;
using AnyShop.Modules.Accounting.Domain.Invoices;
using AnyShop.Modules.Identity.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Accounting.Application.Invoices;

/// <summary>The newest invoices of the whole shop.</summary>
/// <param name="Status">Null for all of them.</param>
/// <param name="Before">The last one that the page has already.</param>
[Requires(Permission.KeepBooks)]
public sealed record GetInvoicesQuery(string? Status, Guid? Before) : IQuery<InvoicesResponse>;

/// <param name="ToRepair">How many the provider refused, or does not accept after many tries.</param>
public sealed record InvoicesResponse(int ToRepair, bool HasMore, IReadOnlyList<InvoiceResponse> Invoices);

/// <summary>The invoices of one order, the oldest first.</summary>
[Requires(Permission.Sell, Permission.ViewOrders, Permission.KeepBooks)]
public sealed record GetOrderInvoicesQuery(Guid OrderId) : IQuery<OrderInvoices>;

/// <param name="IsConnected">Without a provider, nobody can ask for one.</param>
public sealed record OrderInvoices(bool IsConnected, IReadOnlyList<InvoiceResponse> Invoices);

/// <param name="Buyer">Without the details of a person for whoever may not see contact details (rule 10.7).</param>
/// <param name="Counts">The invoice that counts now: not one that was replaced, and no adjustment.</param>
public sealed record InvoiceResponse(
    Guid Id, Guid OrderId, string OrderNumber, InvoiceKind Kind, InvoiceStatus Status, string? Form, string? Number, string? LookupCode, string? TaxOfficeCode, Guid? RefersToId, InvoiceBuyer Buyer,
    decimal Net, decimal Tax, decimal Total, string? Problem, bool IsBuyerHidden, bool Counts, DateTimeOffset CreatedAt, DateTimeOffset? IssuedAt, ActorResponse Actor);

/// <summary>The invoice as the provider shows it.</summary>
[Requires(Permission.Sell, Permission.ViewOrders, Permission.KeepBooks)]
public sealed record GetInvoiceFileQuery(Guid Id) : IQuery<InvoiceFile>;

public sealed record InvoiceFile(string Name, byte[] Pdf);

internal sealed class InvoiceReader(IActorNames actorNames, ICurrentAccess access)
{
    /// <summary>After so many tries, waiting alone does not help any more.</summary>
    public const int ManyFailures = 5;

    public bool SeesBuyer => access.Get().Has(Permission.KeepBooks) || access.Get().Has(Permission.ViewContacts);

    /// <param name="replaced">The ones that another issued invoice replaced.</param>
    public async Task<IReadOnlyList<InvoiceResponse>> ReadAsync(IReadOnlyList<Invoice> invoices, IReadOnlySet<Guid> replaced, CancellationToken ct)
    {
        var names = await actorNames.LoadAsync(invoices.Select(i => i.Actor), ct);
        return [.. invoices.Select(i => new InvoiceResponse(i.Id, i.OrderId, i.OrderNumber, i.Kind, i.Status, i.Form, i.Number, i.LookupCode, i.TaxOfficeCode, i.RefersToId, SeesBuyer ? i.Content.Buyer : i.Content.Buyer.Masked(), i.Content.Net,
            i.Content.Tax, i.Content.Total, i.Problem, !SeesBuyer && i.Content.Buyer.IsPersonal, i is { Status: InvoiceStatus.Issued, Kind: not InvoiceKind.Adjustment } && !replaced.Contains(i.Id), i.CreatedAt, i.IssuedAt, names[i.Actor]))];
    }
}

internal sealed class GetInvoicesQueryHandler(IReadDb db, InvoiceReader reader, ICurrentAccess access) : IQueryHandler<GetInvoicesQuery, InvoicesResponse>
{
    private const int PageSize = 50;

    public async Task<Result<InvoicesResponse>> HandleAsync(GetInvoicesQuery query, CancellationToken ct)
    {
        if (!access.SeesWholeShop())
        {
            return BookErrors.WholeShop;
        }

        // Something that is no status finds nothing.
        InvoiceStatus? status = query.Status is null ? null : Enum.TryParse<InvoiceStatus>(query.Status, out var known) ? known : (InvoiceStatus)(-1);
        var found = await db.Query<Invoice>().Where(i => (status == null || i.Status == status) && (query.Before == null || i.CreatedAt < db.Query<Invoice>().Where(b => b.Id == query.Before).Select(b => b.CreatedAt).First()))
            .OrderByDescending(i => i.CreatedAt).Take(PageSize + 1).ToListAsync(ct);
        var page = found.Take(PageSize).ToList();
        var ids = page.ConvertAll(i => i.Id);
        var replaced = await db.Query<Invoice>().Where(i => i.Kind == InvoiceKind.Replacement && i.Status == InvoiceStatus.Issued && ids.Contains(i.RefersToId!.Value)).Select(i => i.RefersToId!.Value).ToListAsync(ct);
        return new InvoicesResponse(await db.Query<Invoice>().CountAsync(i => i.Status == InvoiceStatus.Refused || (i.Status == InvoiceStatus.Waiting && i.Failures >= InvoiceReader.ManyFailures), ct), found.Count > PageSize, await reader.ReadAsync(page, replaced.ToHashSet(), ct));
    }
}

internal sealed class GetOrderInvoicesQueryHandler(IReadDb db, InvoiceReader reader, InvoiceAccess access) : IQueryHandler<GetOrderInvoicesQuery, OrderInvoices>
{
    public async Task<Result<OrderInvoices>> HandleAsync(GetOrderInvoicesQuery query, CancellationToken ct)
    {
        if (!await access.CanUseAsync(query.OrderId, ct))
        {
            return InvoiceErrors.UnknownOrder;
        }

        var all = await db.Query<Invoice>().Where(i => i.OrderId == query.OrderId).OrderBy(i => i.CreatedAt).ToListAsync(ct);
        var replaced = all.Where(i => i is { Kind: InvoiceKind.Replacement, Status: InvoiceStatus.Issued }).Select(i => i.RefersToId!.Value).ToHashSet();
        return new OrderInvoices(await db.Query<InvoiceAccount>().AnyAsync(a => a.RemovedAt == null, ct), await reader.ReadAsync(all, replaced, ct));
    }
}

internal sealed class GetInvoiceFileQueryHandler(IReadDb db, InvoiceAccounts accounts, InvoiceAccess access, InvoiceReader reader) : IQueryHandler<GetInvoiceFileQuery, InvoiceFile>
{
    public async Task<Result<InvoiceFile>> HandleAsync(GetInvoiceFileQuery query, CancellationToken ct)
    {
        if (await db.Query<Invoice>().SingleOrDefaultAsync(i => i.Id == query.Id, ct) is not { Number: { } number, Form: { } form } invoice || !await access.CanUseAsync(invoice.OrderId, ct))
        {
            return InvoiceErrors.Unknown;
        }

        if (!reader.SeesBuyer && invoice.Content.Buyer.IsPersonal)
        {
            return InvoiceErrors.BuyerHidden;
        }

        var link = await db.Query<InvoiceAccount>().SingleAsync(a => a.Id == invoice.AccountId, ct);
        if (accounts.Find(link.Provider) is not { } provider || accounts.Open(link) is not { } account)
        {
            return InvoiceErrors.NotConnected;
        }

        return await provider.GetFileAsync(account, form, number, ct) switch
        {
            { Value: { } pdf } => new InvoiceFile($"{number}.pdf", pdf),
            { Refusal: { } why } => Error.Conflict("provider_refused", $"{provider.Info.Name} says: {why}"),
            _ => InvoiceErrors.NoAnswer,
        };
    }
}
