using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Outbox;
using AnyShop.Common.Domain;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Accounting.Domain.Invoices;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Identity.Contracts;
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

/// <summary>The account has another series or password now, so what was refused gets another try.</summary>
internal sealed class AgainInvoiceWorker(IReadDb db, IInvoiceRepository invoices, InvoiceDesk desk, IUnitOfWork unitOfWork) : IOutboxHandler
{
    public string Kind => InvoiceWork.Again;

    public async Task<TimeSpan?> HandleAsync(Guid subjectId, int attempt, CancellationToken ct)
    {
        var orderId = await db.Query<Invoice>().Where(i => i.Id == subjectId).Select(i => i.OrderId).SingleAsync(ct);
        await unitOfWork.InTransactionAsync<bool>(InvoiceLock.Of(orderId), async () =>
        {
            if (await invoices.FindAsync(subjectId, ct) is not { Status: InvoiceStatus.Refused } invoice)
            {
                return true;
            }

            var again = await desk.AgainAsync(invoice, buyer: null, ct);
            return again.IsSuccess ? true : again.Error;
        }, ct);
        return null;
    }
}

/// <summary>
/// Asks the provider to issue an invoice, always outside a transaction. If its answer gets lost, the shop first asks what
/// became of the invoice, so there is never a second one.
/// </summary>
internal sealed partial class IssueInvoiceWorker(
    IReadDb db, IInvoiceRepository invoices, InvoiceAccounts accounts, InvoiceLane lane, IOutbox outbox, IOwnerMessages owner, IUnitOfWork unitOfWork, TimeProvider clock,
    ILogger<IssueInvoiceWorker> logger) : IOutboxHandler
{
    private const string WasThere = "The provider had this invoice already, for example because the shop was restored from a backup. Compare the buyer and the amounts with the PDF file.";

    /// <summary>A request that is still on its way can make an invoice later. Longer than two requests may take.</summary>
    private static readonly TimeSpan UntilUnknownIsSure = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan UntilSomebodyRepairsIt = TimeSpan.FromMinutes(30);

    public string Kind => InvoiceWork.Issue;

    public async Task<TimeSpan?> HandleAsync(Guid subjectId, int attempt, CancellationToken ct)
    {
        if (lane.TryEnter() is { } wait)
        {
            return wait;
        }

        try
        {
            return await IssueAsync(subjectId, ct);
        }
        finally
        {
            lane.Leave();
        }
    }

    private async Task<TimeSpan?> IssueAsync(Guid id, CancellationToken ct)
    {
        if (await db.Query<Invoice>().SingleOrDefaultAsync(i => i.Id == id, ct) is not { Status: InvoiceStatus.Waiting } invoice)
        {
            return null;
        }

        var link = await db.Query<InvoiceAccount>().SingleAsync(a => a.Id == invoice.AccountId, ct);
        if (link.RemovedAt is not null)
        {
            await ChangeAsync(invoice, i => i.Stop("The account at the provider was disconnected. As soon as the owner connects it again, AnyShop goes on."), ct);
            return null;
        }

        if (accounts.Find(link.Provider) is not { } provider || accounts.Open(link) is not { } account)
        {
            await ChangeAsync(invoice, i => i.Fail("The server cannot read the password of this account any more. The owner has to enter it again on the page \"Invoices\".", hasReason: false), ct);
            return UntilSomebodyRepairsIt;
        }

        if (link.Problem is not null && await db.Query<Invoice>().AnyAsync(i => i.AccountId == link.Id && i.Status == InvoiceStatus.Waiting && i.CreatedAt < invoice.CreatedAt, ct))
        {
            // One of them is enough to see whether the password works again. Many wrong ones could lock the account.
            return UntilSomebodyRepairsIt;
        }

        if (invoice.TriedAt is { } triedAt)
        {
            var earlier = await provider.FindAsync(account, invoice.Id, ct);
            if (earlier.Value is { } found)
            {
                return await FinishAsync(invoice, link, found, note: null, ct);
            }

            if (!earlier.IsUnknown)
            {
                return await FailAsync(invoice, link, earlier.Refusal, earlier.IsLockedOut, ct);
            }

            if (clock.GetUtcNow() - triedAt < UntilUnknownIsSure)
            {
                return UntilUnknownIsSure;
            }

            if (invoice is { HasReason: true, Failures: >= InvoiceReader.ManyFailures })
            {
                // It always fails with a reason, and the provider does not have it. Somebody has to look at it.
                return await RefuseAsync(invoice, link, invoice.Problem!, ct);
            }
        }

        InvoiceReference? refersTo = null;
        if (invoice.RefersToId is { } firstId)
        {
            var first = await db.Query<Invoice>().SingleAsync(i => i.Id == firstId, ct);
            refersTo = new InvoiceReference(first.Form!, first.Number!, first.IssuedAt!.Value);
            if (!provider.IsSameKind(first.Form!, link.Form))
            {
                await ChangeAsync(invoice, i => i.Stop($"The invoice {first.Number} has another kind of form than the series of the account now. The owner has to choose a series of the same kind until this one is issued."), ct);
                return null;
            }
        }

        if (!await ChangeAsync(invoice, i => i.Try(link.Form, link.Series, clock.GetUtcNow()), ct))
        {
            return null;
        }

        var answer = await provider.IssueAsync(account, new InvoiceOrder(invoice.Id, new InvoiceForm(link.Form, link.Series), invoice.Kind, invoice.Content, refersTo), ct);
        if (answer.Value is { } issued)
        {
            return await FinishAsync(invoice, link, issued, note: null, ct);
        }

        if (answer.IsLockedOut)
        {
            await ChangeAsync(invoice, i => i.TakeBackTry(invoice), ct);
            return await FailAsync(invoice, link, answer.Refusal, isLockedOut: true, ct);
        }

        if (answer.Refusal is null || answer.IsBroken)
        {
            return await FailAsync(invoice, link, answer.Refusal, isLockedOut: false, ct);
        }

        // An earlier try may have worked, and this one is refused only because of that.
        var there = await provider.FindAsync(account, invoice.Id, ct);
        if (there.Value is { } known)
        {
            return await FinishAsync(invoice, link, known, invoice.TriedAt is null ? WasThere : null, ct);
        }

        return there.IsUnknown && !answer.IsKnown ? await RefuseAsync(invoice, link, answer.Refusal, ct) : await FailAsync(invoice, link, there.Refusal ?? answer.Refusal, there.IsLockedOut, ct);
    }

    private async Task<TimeSpan?> FinishAsync(Invoice invoice, InvoiceAccount link, IssuedInvoice issued, string? note, CancellationToken ct)
    {
        await ChangeAsync(invoice, i => i.Issue(issued.Number, issued.LookupCode, issued.TaxOfficeCode, note, issued.IssuedAt ?? clock.GetUtcNow()), ct);
        if (link.Problem is not null)
        {
            await NoticeAsync(link.Id, null, ct);
        }

        return null;
    }

    private async Task<TimeSpan?> RefuseAsync(Invoice invoice, InvoiceAccount link, string why, CancellationToken ct)
    {
        await ChangeAsync(invoice, async i =>
        {
            if (!await invoices.AnyRefusedAsync(ct))
            {
                // One message is enough. The page shows the others.
                await owner.TellAsync("An electronic invoice was refused", $"The provider refused the invoice of order {i.OrderNumber}: {why} The sale is not affected. The page \"Invoices\" shows all that were refused.", ct);
            }

            i.Refuse(why);
        }, ct);
        LogRefused(invoice.Id, link.Provider);
        return null;
    }

    /// <summary>Nobody knows what happened, or the provider cannot do it now. The shop asks again (rule 10.4).</summary>
    /// <param name="refusal">In the words of the provider, or null without an answer.</param>
    private async Task<TimeSpan?> FailAsync(Invoice invoice, InvoiceAccount link, string? refusal, bool isLockedOut, CancellationToken ct)
    {
        if (isLockedOut)
        {
            await NoticeAsync(link.Id, refusal, ct);
        }
        else if (refusal is null)
        {
            lane.Close();
        }

        await ChangeAsync(invoice, i => i.Fail(isLockedOut ? $"The provider does not accept the password of the shop: {refusal}" : refusal ?? "The provider does not answer at the moment. AnyShop keeps asking.",
            hasReason: refusal is not null && !isLockedOut), ct);
        LogNoAnswer(invoice.Id, link.Provider, invoice.Failures + 1);
        return isLockedOut ? UntilSomebodyRepairsIt : TimeSpan.FromSeconds(Math.Min(1800, 15 * Math.Pow(2, Math.Min(invoice.Failures, 10))));
    }

    private Task<bool> ChangeAsync(Invoice invoice, Action<Invoice> change, CancellationToken ct) => ChangeAsync(invoice, i =>
    {
        change(i);
        return Task.CompletedTask;
    }, ct);

    /// <returns>False if it does not wait any more.</returns>
    private async Task<bool> ChangeAsync(Invoice invoice, Func<Invoice, Task> change, CancellationToken ct) => (await unitOfWork.InTransactionAsync<bool>(InvoiceLock.Of(invoice.OrderId), async () =>
    {
        if (await invoices.FindAsync(invoice.Id, ct) is not { Status: InvoiceStatus.Waiting } current)
        {
            return false;
        }

        await change(current);
        return true;
    }, ct)).Value;

    /// <param name="problem">Null if the password works again. Then nobody has to wait any more.</param>
    private Task NoticeAsync(Guid accountId, string? problem, CancellationToken ct) => unitOfWork.InTransactionAsync<bool>(InvoiceLock.Account, async () =>
    {
        (await invoices.FindAccountAsync(ct))?.Notice(problem);
        foreach (var id in problem is null ? await db.Query<Invoice>().Where(i => i.AccountId == accountId && i.Status == InvoiceStatus.Waiting).Select(i => i.Id).ToListAsync(ct) : [])
        {
            await outbox.WakeAsync(InvoiceWork.Issue, id, ct);
        }

        return true;
    }, ct);

    [LoggerMessage(LogLevel.Warning, "The provider {Provider} refused the invoice {InvoiceId}")]
    private partial void LogRefused(Guid invoiceId, string provider);

    [LoggerMessage(LogLevel.Warning, "The provider {Provider} gave no usable answer about the invoice {InvoiceId}, {Failures} times in a row")]
    private partial void LogNoAnswer(Guid invoiceId, string provider, int failures);
}
