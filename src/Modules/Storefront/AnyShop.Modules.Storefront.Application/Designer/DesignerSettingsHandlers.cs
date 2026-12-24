using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Application.Secrets;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Storefront.Domain.Designer;
using AnyShop.Modules.Storefront.Domain.Wishes;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Storefront.Application.Designer;

/// <summary>Opens the key, and counts what the designer did.</summary>
internal sealed class DesignerAccounts(ISecretBox secrets, IBuiltInWorkers workers, IReadDb db, TimeProvider clock)
{
    private const string Purpose = "ai-designer";
    public const string LockKey = "ai-designer";
    public const int NormalPerDay = 30;
    public const int MostPerDay = 200;

    public bool CanKeepSecrets => secrets.IsReady;

    public string Close(string key) => secrets.Close(Purpose, key);

    /// <returns>Null if the key was saved with another key of the server.</returns>
    public DesignerSetup? Open(DesignerAccount account) => secrets.Open(Purpose, account.KeyBox) is { } key
        ? new DesignerSetup(account.Provider, account.Address is null ? null : new Uri(account.Address), account.Model, key) : null;

    /// <returns>Why it cannot work, for the owner. Null if it can.</returns>
    public async Task<string?> FindProblemAsync(DesignerAccount account, CancellationToken ct) => Open(account) is null
        ? "The server has another Secrets:Key than before, so it cannot open the saved key. Enter it again." : await workers.FindProblemAsync(account.WorkerId, ct);

    /// <summary>Of all built-in designers, so a new key does not start the day anew.</summary>
    public Task<int> CountTodayAsync(CancellationToken ct)
    {
        var since = clock.GetUtcNow().AddDays(-1);
        return db.Query<DesignWish>().CountAsync(w => w.BuiltInAt >= since, ct);
    }

    public async Task<DesignerResponse> ShowAsync(DesignerAccount? account, CancellationToken ct) =>
        new(account?.Provider, account?.Address, account?.Model, account?.MostPerDay ?? NormalPerDay, secrets.IsReady, await CountTodayAsync(ct),
            account is null ? null : await FindProblemAsync(account, ct));
}

internal sealed class GetDesignerQueryHandler(IDesignerRepository designers, DesignerAccounts accounts) : IQueryHandler<GetDesignerQuery, DesignerResponse>
{
    public async Task<Result<DesignerResponse>> HandleAsync(GetDesignerQuery query, CancellationToken ct) => await accounts.ShowAsync(await designers.FindAsync(ct), ct);
}

internal sealed class SetUpDesignerCommandHandler(
    IDesignerRepository designers, DesignerAccounts accounts, IDesignerAi ai, IBuiltInWorkers workers, IAuditLog audit, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<SetUpDesignerCommand, DesignerResponse>
{
    public async Task<Result<DesignerResponse>> HandleAsync(SetUpDesignerCommand command, CancellationToken ct)
    {
        if (!accounts.CanKeepSecrets)
        {
            return DesignerErrors.NoSecrets;
        }

        var checks = new InputChecks();
        checks.That(command.Provider is not null, "provider", "Choose a provider.");
        var model = checks.Text(command.Model, "model", "The model", 100);
        checks.That(command.MostPerDay is >= 1 and <= DesignerAccounts.MostPerDay, "mostPerDay", $"Choose 1 to {DesignerAccounts.MostPerDay} wishes in a day.");
        Uri? address = null;
        if (command.Provider == AiProvider.Compatible)
        {
            checks.That(command.Address?.Length <= 200 && Uri.TryCreate(command.Address, UriKind.Absolute, out address) && address.Scheme == Uri.UriSchemeHttps
                && address.UserInfo.Length == 0 && address.IsDefaultPort && address.Query.Length == 0 && address.Fragment.Length == 0,
                "address", "Enter the https address of the provider, such as https://openrouter.ai/api/v1, without a port and without anything after a question mark.");
        }

        var old = await designers.FindAsync(ct);
        var key = checks.OptionalText(command.Key, "key", "The key", 500);
        if (key is null && old is not null && old.Provider == command.Provider && old.Address == address?.ToString())
        {
            // Never to another address: somebody could collect the saved key there.
            key = accounts.Open(old)?.Key;
        }

        checks.That(key is not null, "key", "Enter the key of the provider.");
        if (checks.Error is { } error)
        {
            return error;
        }

        // Before the transaction, because the provider can be slow.
        var tried = await ai.TryAsync(new DesignerSetup(command.Provider!.Value, address, model, key!), ct);
        if (!tried.IsSuccess)
        {
            return tried.Error;
        }

        return await unitOfWork.InTransactionAsync<DesignerResponse>(DesignerAccounts.LockKey, async () =>
        {
            if (await designers.FindAsync(ct) is { } current)
            {
                designers.Remove(current);
            }

            var worker = await workers.HireAsync(AiJob.Design, "AI designer of this server", command.MostPerDay!.Value, ct);
            var account = DesignerAccount.Create(command.Provider.Value, address?.ToString(), model, accounts.Close(key!), command.MostPerDay.Value, worker, clock.GetUtcNow());
            designers.Add(account);
            audit.Record(new AuditEvent("ai-designer.changed", "AI designer", account.Id.ToString(), $"Set up the AI designer with {account.Provider}, model {account.Model}")
            {
                After = new { account.Provider, account.Address, account.Model, account.MostPerDay },
            });
            return await accounts.ShowAsync(account, ct);
        }, ct);
    }
}

internal sealed class RemoveDesignerCommandHandler(IDesignerRepository designers, DesignerAccounts accounts, IBuiltInWorkers workers, IAuditLog audit, IUnitOfWork unitOfWork)
    : ICommandHandler<RemoveDesignerCommand, DesignerResponse>
{
    public async Task<Result<DesignerResponse>> HandleAsync(RemoveDesignerCommand command, CancellationToken ct) =>
        await unitOfWork.InTransactionAsync<DesignerResponse>(DesignerAccounts.LockKey, async () =>
        {
            if (await designers.FindAsync(ct) is not { } account)
            {
                return DesignerErrors.NotSetUp;
            }

            designers.Remove(account);
            await workers.CloseAsync(AiJob.Design, ct);
            audit.Record(new AuditEvent("ai-designer.removed", "AI designer", account.Id.ToString(), "Removed the AI designer and its key"));
            return await accounts.ShowAsync(null, ct);
        }, ct);
}
