using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Orders.Domain.Pricing;
using AnyShop.Modules.Orders.Domain.Rules;
using Microsoft.Extensions.Logging;

namespace AnyShop.Modules.Orders.Application.Rules;

/// <summary>Brings the published rules to a sale. The counter, the web shop, exchanges and quotes all go through here.</summary>
internal sealed partial class ShopRules(IConfigurationReader configuration, ISettings settings, Currency currency, TimeProvider clock, ILogger<ShopRules> logger)
{
    public async Task<IReadOnlyList<ShopRule>> GetAsync(CancellationToken ct)
    {
        var rules = new List<ShopRule>();
        foreach (var (key, item) in await configuration.GetItemsAsync(RulesSection.SectionName, ct))
        {
            if (RuleFile.Read(key, item, currency, []) is { } rule)
            {
                rules.Add(rule);
            }
            else
            {
                // Only after an update that reads rules in another way. The shop goes on selling, and the page "Shop rules" shows it.
                LogUnreadable(key);
            }
        }

        return rules;
    }

    [LoggerMessage(LogLevel.Error, "The published rule {Key} cannot be read, so it does not count. Look at the page \"Shop rules\"")]
    private partial void LogUnreadable(string key);

    /// <summary>Takes the discounts of the rules off the items.</summary>
    /// <param name="at">Now if it is empty.</param>
    public async Task<(IReadOnlyList<PricedItem> Items, RuleOutcome Outcome)> ApplyAsync(
        IReadOnlyList<PricedItem> items, IReadOnlyDictionary<Guid, VariantInfo> variants, RulePlace place, CancellationToken ct, DateTimeOffset? at = null)
    {
        if (SalePricing.IsTooLarge(items))
        {
            // The pricing refuses it with a message.
            return (items, new RuleOutcome([.. items.Select(_ => 0m)], []));
        }

        var outcome = RuleBook.Apply(await GetAsync(ct), [.. items.Select(i => new RuleLine(variants[i.VariantId].Kind, variants[i.VariantId].ProductId, i.Quantity, i.UnitPrice))],
            await GetMomentAsync(place, at ?? clock.GetUtcNow(), ct), currency);
        return ([.. items.Select((item, i) => item with { RuleDiscount = outcome.Discounts[i] })], outcome);
    }

    public async Task<RuleMoment> GetMomentAsync(RulePlace place, DateTimeOffset at, CancellationToken ct)
    {
        var calendar = await BusinessCalendar.LoadAsync(settings, ct);
        var wall = TimeZoneInfo.ConvertTime(at, calendar.Zone).DateTime;
        return new RuleMoment(place, calendar.DayOf(at), DateOnly.FromDateTime(wall), TimeOnly.FromDateTime(wall));
    }

    /// <summary>Whether a real sale may happen: nothing refuses it, and everything is confirmed.</summary>
    /// <param name="confirmed">What somebody confirmed. Another text needs another confirmation.</param>
    public static Result Check(RuleOutcome outcome, IReadOnlyCollection<ConfirmedRule>? confirmed) =>
        outcome.Refusal is { } refusal ? RuleErrors.Refused(refusal)
        : outcome.ToConfirm.FirstOrDefault(r => confirmed?.Contains(new ConfirmedRule(r.Key, r.Then.Text)) != true) is { } open ? RuleErrors.NotConfirmed(open) : Result.Success;
}

/// <param name="Text">What the person read and confirmed.</param>
public sealed record ConfirmedRule(string? Key, string? Text);

/// <param name="Do">What it does: percent, amount, cheapestFree, freeDelivery, refuse, confirm or remind.</param>
/// <param name="Amount">How much cheaper it makes the sale.</param>
public sealed record RuleResponse(string Key, string Name, string Do, decimal Amount, string? Text)
{
    internal static IReadOnlyList<RuleResponse> From(RuleOutcome outcome) =>
        [.. outcome.Applied.Select(a => new RuleResponse(a.Rule.Key, a.Rule.Name, a.Rule.Then.Do.ToString(), a.Amount, a.Rule.Then.Text))];
}
