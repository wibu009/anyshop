using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Outbox;
using AnyShop.Common.Domain;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Accounting.Domain.Invoices;
using AnyShop.Modules.Configuration.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AnyShop.Modules.Accounting.Application.Invoices;

/// <summary>Writes an invoice for a sale by itself, if the shop wants that and nobody was faster.</summary>
internal sealed class SaleInvoiceWorker(InvoiceDesk desk, IReadDb db, ISettings settings, IUnitOfWork unitOfWork) : IOutboxHandler
{
    public string Kind => InvoiceWork.Sale;

    public async Task<TimeSpan?> HandleAsync(Guid subjectId, int attempt, CancellationToken ct)
    {
        if (!await settings.GetAsync(InvoiceSettings.ForEverySale, ct) || !await db.Query<InvoiceAccount>().AnyAsync(a => a.RemovedAt == null, ct))
        {
            return null;
        }

        if (attempt == 1 && await settings.GetAsync(InvoiceSettings.MinutesToWait, ct) is > 0 and var minutes)
        {
            return TimeSpan.FromMinutes((double)minutes);
        }

        await unitOfWork.InTransactionAsync<bool>(InvoiceLock.Of(subjectId), async () =>
        {
            // Also not again if somebody gave one up: that person does it in the portal of the provider.
            if (await db.Query<Invoice>().AnyAsync(i => i.OrderId == subjectId, ct))
            {
                return true;
            }

            var written = await desk.WriteAsync(subjectId, InvoiceBuyer.Nobody, Actor.System, ct);
            return written.IsSuccess ? true : written.Error;
        }, ct);
        return null;
    }
}

/// <summary>Goods came back that are on an invoice, so another invoice has to take them off.</summary>
internal sealed class ReturnInvoiceWorker(IInvoiceRepository invoices, ISoldGoods goods, InvoiceDesk desk, IUnitOfWork unitOfWork, TimeProvider clock) : IOutboxHandler
{
    private static readonly TimeSpan UntilTheFirstIsThere = TimeSpan.FromMinutes(5);

    public string Kind => InvoiceWork.Return;

    public async Task<TimeSpan?> HandleAsync(Guid subjectId, int attempt, CancellationToken ct)
    {
        if (await goods.FindReturnAsync(subjectId, ct) is not { HandedOverAt: not null, Lines.Count: > 0 } back)
        {
            return null;
        }

        var isDone = await unitOfWork.InTransactionAsync<bool>(InvoiceLock.Of(back.OrderId), async () =>
        {
            var all = await invoices.ListAsync(back.OrderId, ct);
            if (InvoiceDesk.CurrentOf(all) is not { } current || current.CoveredReturnIds.Contains(subjectId) || all.Any(i => i.ReturnId == subjectId))
            {
                return true;
            }

            if (current.Status != InvoiceStatus.Issued)
            {
                // It has no number yet that the other one could name.
                return false;
            }

            desk.Send(current.Adjust(subjectId, InvoiceDesk.LinesOf(back), Actor.System, clock.GetUtcNow()));
            return true;
        }, ct);
        return isDone.Value ? null : UntilTheFirstIsThere;
    }
}

/// <summary>
/// Asks the provider to issue an invoice, always outside a transaction. If its answer gets lost, the shop first asks what
/// became of the invoice, so there is never a second one.
/// </summary>
internal sealed partial class IssueInvoiceWorker(
    IReadDb db, IInvoiceRepository invoices, InvoiceAccounts accounts, IUnitOfWork unitOfWork, TimeProvider clock, ILogger<IssueInvoiceWorker> logger) : IOutboxHandler
{
    /// <summary>A request that is still on its way can make an invoice later. Longer than two requests may take.</summary>
    private static readonly TimeSpan UntilUnknownIsSure = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan UntilSomebodyRepairsIt = TimeSpan.FromMinutes(30);

    public string Kind => InvoiceWork.Issue;

    public async Task<TimeSpan?> HandleAsync(Guid subjectId, int attempt, CancellationToken ct)
    {
        if (await db.Query<Invoice>().SingleOrDefaultAsync(i => i.Id == subjectId, ct) is not { Status: InvoiceStatus.Waiting } invoice)
        {
            return null;
        }

        var link = await db.Query<InvoiceAccount>().SingleAsync(a => a.Id == invoice.AccountId, ct);
        if (accounts.Find(link.Provider) is not { } provider || accounts.Open(link) is not { } account)
        {
            await FailAsync(invoice, link.RemovedAt is null ? "The server cannot read the password of this account any more. The owner has to enter it again on the page \"Invoices\"."
                : "The account at the provider was disconnected. Connect it again, or give this invoice up.", isSure: link.RemovedAt is not null, ct);
            return link.RemovedAt is null ? UntilSomebodyRepairsIt : null;
        }

        if (invoice.TriedAt is { } triedAt)
        {
            var earlier = await provider.FindAsync(account, invoice.Id, ct);
            if (earlier.Value is { } found)
            {
                await IssueAsync(invoice, link, found, ct);
                return null;
            }

            if (!earlier.IsUnknown)
            {
                return await NoAnswerAsync(invoice, link, earlier.Refusal, earlier.IsLockedOut, ct);
            }

            if (clock.GetUtcNow() - triedAt < UntilUnknownIsSure)
            {
                return UntilUnknownIsSure;
            }
        }

        InvoiceReference? refersTo = null;
        if (invoice.RefersToId is { } firstId)
        {
            var first = await db.Query<Invoice>().SingleAsync(i => i.Id == firstId, ct);
            refersTo = new InvoiceReference(first.Form!, first.Number!, first.IssuedAt!.Value);
        }

        if (!await ChangeAsync(invoice, i => i.Try(clock.GetUtcNow()), ct))
        {
            return null;
        }

        var answer = await provider.IssueAsync(account, new InvoiceOrder(invoice.Id, new InvoiceForm(link.Form, link.Series), invoice.Kind, invoice.Content, refersTo), ct);
        if (answer.Value is { } issued)
        {
            await IssueAsync(invoice, link, issued, ct);
            return null;
        }

        if (answer is { Refusal: { } why, IsLockedOut: false })
        {
            // An earlier try may have worked, and this one is refused only because of that.
            var earlier = await provider.FindAsync(account, invoice.Id, ct);
            if (earlier.Value is { } found)
            {
                await IssueAsync(invoice, link, found, ct);
                return null;
            }

            if (earlier.IsUnknown)
            {
                await ChangeAsync(invoice, i => i.Refuse(why), ct);
                LogRefused(invoice.Id, link.Provider);
                return null;
            }

            return await NoAnswerAsync(invoice, link, earlier.Refusal, earlier.IsLockedOut, ct);
        }

        if (answer.IsLockedOut)
        {
            await ChangeAsync(invoice, i => i.TakeBackTry(invoice.TriedAt), ct);
        }

        return await NoAnswerAsync(invoice, link, answer.Refusal, answer.IsLockedOut, ct);
    }

    private async Task IssueAsync(Invoice invoice, InvoiceAccount link, IssuedInvoice issued, CancellationToken ct)
    {
        await ChangeAsync(invoice, i => i.Issue(link.Form, issued.Number, issued.LookupCode, issued.TaxOfficeCode, issued.IssuedAt ?? clock.GetUtcNow()), ct);
        if (link.Problem is not null)
        {
            await NoticeAsync(null, ct);
        }
    }

    private async Task<TimeSpan?> NoAnswerAsync(Invoice invoice, InvoiceAccount link, string? refusal, bool isLockedOut, CancellationToken ct)
    {
        if (isLockedOut)
        {
            await NoticeAsync(refusal, ct);
        }

        await FailAsync(invoice, isLockedOut ? $"The provider does not accept the password of the shop: {refusal}" : refusal ?? "The provider does not answer at the moment. AnyShop keeps asking.", isSure: false, ct);
        LogNoAnswer(invoice.Id, link.Provider, invoice.Failures + 1);
        return isLockedOut ? UntilSomebodyRepairsIt : TimeSpan.FromSeconds(Math.Min(1800, 15 * Math.Pow(2, Math.Min(invoice.Failures, 10))));
    }

    /// <param name="isSure">Nobody tries it again until somebody says so.</param>
    private Task FailAsync(Invoice invoice, string problem, bool isSure, CancellationToken ct) => ChangeAsync(invoice, i =>
    {
        if (isSure)
        {
            i.Stop(problem);
        }
        else
        {
            i.Fail(problem);
        }
    }, ct);

    /// <returns>False if it does not wait any more.</returns>
    private async Task<bool> ChangeAsync(Invoice invoice, Action<Invoice> change, CancellationToken ct) => (await unitOfWork.InTransactionAsync<bool>(InvoiceLock.Of(invoice.OrderId), async () =>
    {
        if (await invoices.FindAsync(invoice.Id, ct) is not { Status: InvoiceStatus.Waiting } current)
        {
            return false;
        }

        change(current);
        return true;
    }, ct)).Value;

    private Task NoticeAsync(string? problem, CancellationToken ct) => unitOfWork.InTransactionAsync<bool>(InvoiceLock.Account, async () =>
    {
        (await invoices.FindAccountAsync(ct))?.Notice(problem);
        return true;
    }, ct);

    [LoggerMessage(LogLevel.Warning, "The provider {Provider} refused the invoice {InvoiceId}")]
    private partial void LogRefused(Guid invoiceId, string provider);

    [LoggerMessage(LogLevel.Warning, "The provider {Provider} gave no usable answer about the invoice {InvoiceId}, {Failures} times in a row")]
    private partial void LogNoAnswer(Guid invoiceId, string provider, int failures);
}
