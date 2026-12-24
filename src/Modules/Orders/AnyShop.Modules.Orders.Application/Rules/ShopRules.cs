using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Orders.Domain.Pricing;
using AnyShop.Modules.Orders.Domain.Rules;

namespace AnyShop.Modules.Orders.Application.Rules;

/// <summary>Brings the published rules to a sale. The counter, the web shop, exchanges and quotes all go through here.</summary>
internal sealed class ShopRules(IConfigurationReader configuration, ISettings settings, Currency currency, TimeProvider clock)
{
    public async Task<IReadOnlyList<ShopRule>> GetAsync(CancellationToken ct) =>
        [.. (await configuration.GetItemsAsync(RulesSection.SectionName, ct)).Select(i => RuleFile.Read(i.Key, i.Value, currency, [])).OfType<ShopRule>()];

    /// <summary>Takes the discounts of the rules off the items.</summary>
    /// <param name="at">Now if it is empty.</param>
    public async Task<(IReadOnlyList<PricedItem> Items, RuleOutcome Outcome)> ApplyAsync(
        IReadOnlyList<PricedItem> items, IReadOnlyDictionary<Guid, VariantInfo> variants, RulePlace place, CancellationToken ct, DateTimeOffset? at = null)
    {
        var outcome = RuleBook.Apply(await GetAsync(ct), [.. items.Select(i => new RuleLine(variants[i.VariantId].Kind, variants[i.VariantId].ProductId, i.Quantity, i.UnitPrice))],
            await GetMomentAsync(place, at ?? clock.GetUtcNow(), ct), currency);
        return ([.. items.Select((item, i) => item with { RuleDiscount = outcome.Discounts[i] })], outcome);
    }

    public async Task<RuleMoment> GetMomentAsync(RulePlace place, DateTimeOffset at, CancellationToken ct)
    {
        var calendar = await BusinessCalendar.LoadAsync(settings, ct);
        return new RuleMoment(place, calendar.DayOf(at), TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(at, calendar.Zone).DateTime));
    }

    /// <summary>Whether a real sale may happen: nothing refuses it, and everything is confirmed.</summary>
    /// <param name="confirmed">The keys of the rules that somebody confirmed.</param>
    public static Result Check(RuleOutcome outcome, IReadOnlyCollection<string>? confirmed) =>
        outcome.Refusal is { } refusal ? RuleErrors.Refused(refusal)
        : outcome.ToConfirm.FirstOrDefault(r => confirmed?.Contains(r.Key) != true) is { } open ? RuleErrors.NotConfirmed(open) : Result.Success;
}

/// <param name="Do">What it does: percent, amount, cheapestFree, freeDelivery, refuse, confirm or remind.</param>
/// <param name="Amount">How much cheaper it makes the sale.</param>
public sealed record RuleResponse(string Key, string Name, string Do, decimal Amount, string? Text)
{
    internal static IReadOnlyList<RuleResponse> From(RuleOutcome outcome) =>
        [.. outcome.Applied.Select(a => new RuleResponse(a.Rule.Key, a.Rule.Name, a.Rule.Then.Do.ToString(), a.Amount, a.Rule.Then.Text))];
}
