using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Storefront.Domain.Designer;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Storefront.Application.Designer;

internal sealed class GetDesignersQueryHandler(IDesignerRepository designers, DesignerAccounts accounts) : IQueryHandler<GetDesignersQuery, DesignersResponse>
{
    public async Task<Result<DesignersResponse>> HandleAsync(GetDesignersQuery query, CancellationToken ct) => await accounts.ShowAsync(await designers.GetAllAsync(ct), ct);
}

internal sealed class SaveDesignerCommandHandler(
    IDesignerRepository designers, IReadDb db, DesignerAccounts accounts, IDesignerAi ai, IBuiltInWorkers workers, IAuditLog audit, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<SaveDesignerCommand, DesignersResponse>
{
    public async Task<Result<DesignersResponse>> HandleAsync(SaveDesignerCommand command, CancellationToken ct)
    {
        if (!accounts.CanKeepSecrets)
        {
            return DesignerErrors.NoSecrets;
        }

        var checks = new InputChecks();
        checks.That(command.Id != Guid.Empty, "id", "The AI needs an ID.");
        var name = checks.Text(command.Name, "name", "Name", 60);
        var style = checks.OptionalText(command.Style, "style", "The description", 500) ?? "";
        var model = checks.Text(command.Model, "model", "The model", 100);
        checks.That(command.MostPerDay is >= 1 and <= DesignerAccounts.MostPerDay, "mostPerDay", $"Choose 1 to {DesignerAccounts.MostPerDay} wishes in a day.");
        // Not tracked, so the transaction below reads what is there by then.
        var before = await db.Query<DesignerAccount>().SingleOrDefaultAsync(d => d.Id == command.Id, ct);
        var setup = accounts.Read(checks, command.Provider, command.Address, model, command.Key, before);
        if (checks.Error is { } error)
        {
            return error;
        }

        // Before the transaction, because the provider can be slow.
        var tried = await ai.TryAsync(setup!, ct);
        if (!tried.IsSuccess)
        {
            return tried.Error;
        }

        return await unitOfWork.InTransactionAsync<DesignersResponse>(DesignerAccounts.LockKey, async () =>
        {
            var all = await designers.GetAllAsync(ct);
            var account = all.SingleOrDefault(d => d.Id == command.Id);
            if (account?.ChangedAt != before?.ChangedAt)
            {
                // Otherwise a slow try could bring back a key that the owner replaced a moment ago.
                return DesignerErrors.ChangedMeanwhile;
            }

            if (all.Any(d => d != account && string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                return DesignerErrors.NameTaken;
            }

            var isNew = account is null;
            if (account is null)
            {
                if (all.Count >= DesignerAccount.MostInShop)
                {
                    return DesignerErrors.Enough;
                }

                designers.Add(account = DesignerAccount.Create(command.Id, clock.GetUtcNow()));
            }
            else
            {
                await workers.CloseAsync(account.WorkerId, ct);
            }

            var worker = await workers.HireAsync(AiJob.Design, name, command.MostPerDay!.Value, ct);
            account.Change(name, style, command.Provider!, setup!.IsTyped ? setup.Address.ToString() : null, model, accounts.Close(setup.Key), command.MostPerDay.Value, worker, clock.GetUtcNow());
            audit.Record(new AuditEvent(isNew ? "ai-employee.employed" : "ai-employee.changed", "AI employee", account.Id.ToString(),
                $"{(isNew ? "Employed" : "Changed")} the AI \"{name}\": {account.Provider}, {account.Model}")
            {
                After = new { account.Name, account.Style, account.Provider, account.Address, account.Model, account.MostPerDay },
            });
            await unitOfWork.SaveChangesAsync(ct);
            return await accounts.ShowAsync(await designers.GetAllAsync(ct), ct);
        }, ct);
    }
}

internal sealed class RemoveDesignerCommandHandler(IDesignerRepository designers, DesignerAccounts accounts, IBuiltInWorkers workers, IAuditLog audit, IUnitOfWork unitOfWork)
    : ICommandHandler<RemoveDesignerCommand, DesignersResponse>
{
    public async Task<Result<DesignersResponse>> HandleAsync(RemoveDesignerCommand command, CancellationToken ct) =>
        await unitOfWork.InTransactionAsync<DesignersResponse>(DesignerAccounts.LockKey, async () =>
        {
            if (await designers.FindAsync(command.Id, ct) is not { } account)
            {
                return DesignerErrors.NotFound;
            }

            designers.Remove(account);
            await workers.CloseAsync(account.WorkerId, ct);
            audit.Record(new AuditEvent("ai-employee.removed", "AI employee", account.Id.ToString(), $"Removed the AI \"{account.Name}\" and its key"));
            await unitOfWork.SaveChangesAsync(ct);
            return await accounts.ShowAsync(await designers.GetAllAsync(ct), ct);
        }, ct);
}

internal sealed class PauseDesignerCommandHandler(DesignerBreaks breaks) : ICommandHandler<PauseDesignerCommand, DesignersResponse>
{
    public Task<Result<DesignersResponse>> HandleAsync(PauseDesignerCommand command, CancellationToken ct) => breaks.SetAsync(command.Id, true, ct);
}

internal sealed class CallDesignerBackCommandHandler(DesignerBreaks breaks) : ICommandHandler<CallDesignerBackCommand, DesignersResponse>
{
    public Task<Result<DesignersResponse>> HandleAsync(CallDesignerBackCommand command, CancellationToken ct) => breaks.SetAsync(command.Id, false, ct);
}

internal sealed class DesignerBreaks(IDesignerRepository designers, DesignerAccounts accounts, IAuditLog audit, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<DesignersResponse>> SetAsync(Guid id, bool isPaused, CancellationToken ct) =>
        await unitOfWork.InTransactionAsync<DesignersResponse>(DesignerAccounts.LockKey, async () =>
        {
            if (await designers.FindAsync(id, ct) is not { } account)
            {
                return DesignerErrors.NotFound;
            }

            if (account.IsPaused == isPaused)
            {
                // Somebody else did it already. Its work goes on.
                return await accounts.ShowAsync(await designers.GetAllAsync(ct), ct);
            }

            account.Pause(isPaused, clock.GetUtcNow());
            audit.Record(new AuditEvent("ai-employee.changed", "AI employee", account.Id.ToString(), $"{(isPaused ? "Gave a break to" : "Called back")} the AI \"{account.Name}\""));
            await unitOfWork.SaveChangesAsync(ct);
            return await accounts.ShowAsync(await designers.GetAllAsync(ct), ct);
        }, ct);
}

internal sealed class FindModelsCommandHandler(IDesignerRepository designers, DesignerAccounts accounts, IDesignerAi ai) : ICommandHandler<FindModelsCommand, IReadOnlyList<string>>
{
    public async Task<Result<IReadOnlyList<string>>> HandleAsync(FindModelsCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var setup = accounts.Read(checks, command.Provider, command.Address, "", command.Key, command.Id is { } id ? await designers.FindAsync(id, ct) : null);
        return checks.Error is { } error ? error : await ai.GetModelsAsync(setup!, ct);
    }
}
