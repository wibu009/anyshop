using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Domain.Tabs;

namespace AnyShop.Modules.Orders.Application.Tabs;

/// <summary>Takes something off a tab. The audit log keeps who did it and why, because nobody pays for it any more.</summary>
/// <param name="Open">How much was open on the screen. Refused if somebody else changed it.</param>
[Requires(Permission.Sell)]
[PausedInEmergency]
public sealed record CancelTabLineCommand(Guid TabId, Guid LineId, decimal? Quantity, decimal? Open, string? Reason) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"tab:{TabId}";
}

internal sealed class CancelTabLineCommandHandler(TabDesk desk, IAuditLog audit, ICurrentActor actor, TimeProvider clock) : ICommandHandler<CancelTabLineCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(CancelTabLineCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        Quantity.Check(checks, command.Quantity, "quantity");
        var reason = checks.Text(command.Reason, "reason", "The reason", 200);
        if (checks.Error is { } error)
        {
            return error;
        }

        var tab = await desk.LockAsync(command.TabId, ct);
        if (!tab.IsSuccess)
        {
            return tab.Error;
        }

        var line = tab.Value.Cancel(command.LineId, command.Quantity!.Value, command.Open ?? 0, actor.Get(), clock.GetUtcNow());
        if (!line.IsSuccess)
        {
            return line.Error;
        }

        audit.Record(new AuditEvent("tab.line_cancelled", "Tab", command.TabId.ToString(),
            $"Took {DecimalText.Format(command.Quantity.Value)} × \"{string.Join(", ", new[] { line.Value.ProductName, line.Value.Options }.Where(t => t.Length > 0))}\" for {DecimalText.Format(command.Quantity.Value * line.Value.UnitPrice)} off a tab: {reason}"));
        return command.TabId;
    }
}

/// <summary>For guests who move to another table.</summary>
[Requires(Permission.Sell)]
public sealed record RenameTabCommand(Guid TabId, string? Name) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"tab:{TabId}";
}

internal sealed class RenameTabCommandHandler(TabDesk desk, ITabRepository tabs, IUnitOfWork unitOfWork, IAuditLog audit) : ICommandHandler<RenameTabCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(RenameTabCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var name = checks.Text(command.Name, "name", "The name of the table", 40);
        if (checks.Error is { } error)
        {
            return error;
        }

        var tab = await desk.LockAsync(command.TabId, ct);
        if (!tab.IsSuccess)
        {
            return tab.Error;
        }

        await unitOfWork.LockAsync($"tab-names:{tab.Value.LocationId}", ct);
        if (await tabs.IsNameTakenAsync(tab.Value.LocationId, name, command.TabId, ct))
        {
            return TabErrors.NameTaken(name);
        }

        tab.Value.Rename(name);
        // Without the names, because some are the ones of guests, and the audit log forgets nothing.
        audit.Record(new AuditEvent("tab.renamed", "Tab", command.TabId.ToString(), "Moved a tab to another table"));
        return command.TabId;
    }
}
