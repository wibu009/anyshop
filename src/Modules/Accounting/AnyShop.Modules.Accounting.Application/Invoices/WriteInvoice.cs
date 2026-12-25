using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Accounting.Domain.Invoices;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Accounting.Application.Invoices;

public sealed record BuyerInput(string? Name = null, string? Company = null, string? TaxCode = null, string? Address = null, string? Email = null)
{
    internal InvoiceBuyer Read(InputChecks checks) => InvoiceBuyer.Read(checks, Name, Company, TaxCode, Address, Email);
}

/// <summary>Asks for the invoice of an order (rule 10.11). The same request again changes nothing.</summary>
/// <param name="Buyer">Null for a customer who does not want one.</param>
[Requires(Permission.Sell, Permission.KeepBooks)]
public sealed record WriteInvoiceCommand(Guid OrderId, BuyerInput? Buyer = null) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => InvoiceLock.Of(OrderId);
}

/// <summary>Writes another invoice in place of one with a wrong buyer (rule 10.3).</summary>
/// <param name="Id">Chosen by the client, so it can repeat the command safely.</param>
[Requires(Permission.KeepBooks)]
[PausedInEmergency]
public sealed record ReplaceInvoiceCommand(Guid Id, Guid OrderId, Guid InvoiceId, BuyerInput? Buyer = null) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => InvoiceLock.Of(OrderId);
}

/// <summary>Tries an invoice again that the provider refused.</summary>
/// <param name="Buyer">Null to keep the buyer.</param>
[Requires(Permission.Sell, Permission.KeepBooks)]
public sealed record TryInvoiceAgainCommand(Guid OrderId, Guid InvoiceId, BuyerInput? Buyer = null) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => InvoiceLock.Of(OrderId);
}

/// <summary>Gives an invoice up that the provider refused, for example because somebody wrote it in the portal. Then only somebody who keeps the books can write another one.</summary>
[Requires(Permission.KeepBooks)]
public sealed record GiveInvoiceUpCommand(Guid OrderId, Guid InvoiceId) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => InvoiceLock.Of(OrderId);
}

/// <summary>Whether the current account works where the order was sold.</summary>
internal sealed class InvoiceAccess(ISoldGoods goods, ICurrentAccess access)
{
    public async Task<bool> CanUseAsync(Guid orderId, CancellationToken ct) => await goods.FindOrderAsync(orderId, ct) is { } sold && access.Get().CanUse(sold.LocationId);
}

internal sealed class WriteInvoiceCommandHandler(InvoiceDesk desk, IInvoiceRepository invoices, InvoiceAccess access, ICurrentAccess currentAccess, ICurrentActor actor) : ICommandHandler<WriteInvoiceCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(WriteInvoiceCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var buyer = (command.Buyer ?? new BuyerInput()).Read(checks);
        if (checks.Error is { } error)
        {
            return error;
        }

        if (!await access.CanUseAsync(command.OrderId, ct))
        {
            return InvoiceErrors.UnknownOrder;
        }

        if (!currentAccess.Get().Has(Permission.KeepBooks) && (await invoices.ListAsync(command.OrderId, ct)).Any(i => i is { Kind: InvoiceKind.Original, Status: InvoiceStatus.Dropped }))
        {
            return InvoiceErrors.GivenUp;
        }

        var written = await desk.WriteAsync(command.OrderId, buyer, actor.Get(), ct);
        return written.IsSuccess ? written.Value.Id : written.Error;
    }
}

internal sealed class ReplaceInvoiceCommandHandler(InvoiceDesk desk, IInvoiceRepository invoices, InvoiceAccess access, ICurrentActor actor, IAuditLog audit, TimeProvider clock) : ICommandHandler<ReplaceInvoiceCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(ReplaceInvoiceCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        checks.That(command.Id != Guid.Empty, "id", "Send a new ID.");
        var buyer = (command.Buyer ?? new BuyerInput()).Read(checks);
        if (checks.Error is { } error)
        {
            return error;
        }

        if (!await access.CanUseAsync(command.OrderId, ct))
        {
            return InvoiceErrors.UnknownOrder;
        }

        var all = await invoices.ListAsync(command.OrderId, ct);
        if (all.Any(i => i.Id == command.Id))
        {
            return command.Id;
        }

        if (InvoiceDesk.CurrentOf(all) is not { Status: InvoiceStatus.Issued } current || current.Id != command.InvoiceId)
        {
            return InvoiceErrors.NotIssued;
        }

        // Also one that was given up, because somebody may have written it in the portal.
        if (all.Any(i => i.Kind == InvoiceKind.Adjustment))
        {
            return InvoiceErrors.Adjusted;
        }

        desk.Send(current.Replace(command.Id, buyer, actor.Get(), clock.GetUtcNow()));
        audit.Record(new AuditEvent("invoice.replaced", "Invoice", command.Id.ToString(), $"Replaces the invoice {current.Number} of the order {current.OrderNumber}"));
        return command.Id;
    }
}

internal sealed class TryInvoiceAgainCommandHandler(InvoiceDesk desk, IInvoiceRepository invoices, InvoiceAccess access, ICurrentAccess currentAccess) : ICommandHandler<TryInvoiceAgainCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(TryInvoiceAgainCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var buyer = command.Buyer?.Read(checks);
        if (checks.Error is { } error)
        {
            return error;
        }

        if (!await access.CanUseAsync(command.OrderId, ct))
        {
            return InvoiceErrors.UnknownOrder;
        }

        if ((await invoices.ListAsync(command.OrderId, ct)).SingleOrDefault(i => i.Id == command.InvoiceId) is not { } invoice)
        {
            return InvoiceErrors.Unknown;
        }

        if (invoice.Status != InvoiceStatus.Refused)
        {
            return InvoiceErrors.NotRefused;
        }

        if (invoice.Kind == InvoiceKind.Replacement && !currentAccess.Get().Has(Permission.KeepBooks))
        {
            return AccessErrors.NotAllowed;
        }

        var again = await desk.AgainAsync(invoice, buyer, ct);
        if (!again.IsSuccess)
        {
            return again.Error;
        }

        return invoice.Id;
    }
}

internal sealed class GiveInvoiceUpCommandHandler(IInvoiceRepository invoices, InvoiceAccess access, IAuditLog audit) : ICommandHandler<GiveInvoiceUpCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(GiveInvoiceUpCommand command, CancellationToken ct)
    {
        if (!await access.CanUseAsync(command.OrderId, ct))
        {
            return InvoiceErrors.UnknownOrder;
        }

        if (await invoices.FindAsync(command.InvoiceId, ct) is not { } invoice || invoice.OrderId != command.OrderId)
        {
            return InvoiceErrors.Unknown;
        }

        if (invoice.Status != InvoiceStatus.Refused)
        {
            return invoice.Status == InvoiceStatus.Dropped ? invoice.Id : InvoiceErrors.NotRefused;
        }

        if (invoice.TriedAt is not null)
        {
            return InvoiceErrors.MayExist;
        }

        invoice.Drop();
        audit.Record(new AuditEvent("invoice.dropped", "Invoice", invoice.Id.ToString(), $"Gave up an invoice of the order {invoice.OrderNumber} that the provider refused"));
        return invoice.Id;
    }
}
