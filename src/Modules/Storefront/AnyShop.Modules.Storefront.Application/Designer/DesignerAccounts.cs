using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Secrets;
using AnyShop.Common.Domain;
using AnyShop.Modules.Storefront.Application.Wishes.GetDraftActivity;
using AnyShop.Modules.Storefront.Domain.Designer;
using AnyShop.Modules.Storefront.Domain.Wishes;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Storefront.Application.Designer;

/// <summary>Opens the key, and counts what the designer did.</summary>
internal sealed class DesignerAccounts(ISecretBox secrets, LocalAi local, IBuiltInWorkers workers, IReadDb db, TimeProvider clock)
{
    private const string Purpose = "ai-designer";
    public const string LockKey = "ai-designer";
    public const int NormalPerDay = 30;
    public const int MostPerDay = 200;

    public bool CanKeepSecrets => secrets.IsReady;

    public string Close(string key) => secrets.Close(Purpose, key);

    /// <returns>Null if the key was saved with another key of the server.</returns>
    public DesignerSetup? Open(DesignerAccount account) => secrets.Open(Purpose, account.KeyBox) is { } key
        && local.Find(account.Provider) is { } provider
        ? new DesignerSetup(provider.Dialect, provider.LimitField, new Uri(account.Address ?? provider.Address!), IsTyped: account.Address is not null, account.Model, key) { IsLocal = provider.Key == AiProviders.LocalKey } : null;

    /// <returns>Why it cannot work, for the owner. Null if it can.</returns>
    public async Task<string?> FindProblemAsync(DesignerAccount account, CancellationToken ct) => Open(account) is null
        ? local.Find(account.Provider) is null ? "The server has no Ai:LocalAddress any more, so it does not know where this AI is."
            : "The server has another Secrets:Key than before, so it cannot open the saved key. Enter it again." : await workers.FindProblemAsync(account.WorkerId, ct);

    /// <summary>The wishes that it began, also if somebody else finished them. A new key does not start the day anew.</summary>
    public Task<int> CountTodayAsync(Guid designerId, CancellationToken ct)
    {
        var since = clock.GetUtcNow().AddDays(-1);
        return db.Query<WishStep>().Where(s => s.BegunBy == designerId && s.At >= since).Select(s => s.WishId).Distinct().CountAsync(ct);
    }

    /// <summary>Whether it could take a wish. It may be busy with another one.</summary>
    public async Task<DesignerState> GetStateAsync(DesignerAccount account, CancellationToken ct) => account.IsPaused ? DesignerState.Paused
        : await FindProblemAsync(account, ct) is not null ? DesignerState.Stopped : await CountTodayAsync(account.Id, ct) >= account.MostPerDay ? DesignerState.DoneForToday : DesignerState.Ready;

    /// <summary>Whether others leave this wish alone, because the AI that the person chose will do it.</summary>
    public async Task<bool> IsReservedAsync(DesignWish wish, CancellationToken ct) => wish.ChosenId is { } id
        && await db.Query<DesignerAccount>().SingleOrDefaultAsync(d => d.Id == id, ct) is { } chosen && await GetStateAsync(chosen, ct) == DesignerState.Ready;

    public async Task<DesignersResponse> ShowAsync(IReadOnlyList<DesignerAccount> all, CancellationToken ct)
    {
        var shown = new List<DesignerResponse>();
        foreach (var d in all)
        {
            shown.Add(new DesignerResponse(d.Id, d.Name, d.Style, d.Provider, d.Address, d.Model, d.MostPerDay, await CountTodayAsync(d.Id, ct), d.IsPaused, await FindProblemAsync(d, ct), d.CreatedAt));
        }

        return new DesignersResponse(secrets.IsReady, local.Providers, shown);
    }

    /// <summary>Checks what the owner entered, and finds the key: the new one, or the saved one if it goes to the same place.</summary>
    /// <returns>Null if something is wrong. The checks say what.</returns>
    public DesignerSetup? Read(InputChecks checks, string? providerKey, string? typed, string model, string? newKey, DesignerAccount? old)
    {
        var provider = local.Find(providerKey);
        checks.That(provider is not null, "provider", "Choose a provider.");
        Uri? address = null;
        var isTyped = provider is { Address: null };
        checks.That(provider is null || (isTyped ? typed?.Length <= 200 && Uri.TryCreate(typed, UriKind.Absolute, out address) && address.Scheme == Uri.UriSchemeHttps
            && address.UserInfo.Length == 0 && address.IsDefaultPort && address.Query.Length == 0 && address.Fragment.Length == 0 : Uri.TryCreate(provider.Address, UriKind.Absolute, out address)),
            "address", "Enter the https address of the provider, such as https://openrouter.ai/api/v1, without a port and without anything after a question mark.");
        // A key that somebody typed before choosing a local AI belongs to another provider.
        var key = provider is { NeedsKey: false } ? null : checks.OptionalText(newKey, "key", "The key", 500);
        if (key is null && old is not null && old.Provider == providerKey && old.Address == (isTyped ? address?.ToString() : null))
        {
            // Never to another address: somebody could collect the saved key there.
            key = Open(old)?.Key;
        }

        key ??= provider is { NeedsKey: false } ? "none" : null;
        checks.That(key is not null, "key", "Enter the key of the provider.");
        return checks.Error is null ? new DesignerSetup(provider!.Dialect, provider.LimitField, address!, isTyped, model, key!) { IsLocal = provider.Key == AiProviders.LocalKey } : null;
    }
}

