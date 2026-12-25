using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Orders.Domain.Customers;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Pricing;
using AnyShop.Modules.Orders.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AnyShop.Modules.Orders.Application.Rules;

/// <summary>Brings the published rules to a sale. The counter, the web shop, exchanges and quotes all go through here.</summary>
internal sealed partial class ShopRules(IConfigurationReader configuration, ISettings settings, IReadDb db, IUnitOfWork unitOfWork, Currency currency, TimeProvider clock,
    ILogger<ShopRules> logger)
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
    /// <param name="coupon">What the customer typed. Rules with a code never count without it.</param>
    /// <param name="at">Now if it is empty.</param>
    public async Task<(IReadOnlyList<PricedItem> Items, RuleOutcome Outcome)> ApplyAsync(
        IReadOnlyList<PricedItem> items, IReadOnlyDictionary<Guid, VariantInfo> variants, RulePlace place, CouponAsk? coupon, CancellationToken ct, DateTimeOffset? at = null)
    {
        if (SalePricing.IsTooLarge(items))
        {
            // The pricing refuses it with a message.
            return (items, new RuleOutcome([.. items.Select(_ => 0m)], []));
        }

        var (all, moment) = (await GetAsync(ct), await GetMomentAsync(place, at ?? clock.GetUtcNow(), ct));
        var (own, problem) = coupon is null ? (null, null) : await FindAsync(all, coupon, moment, ct);
        var outcome = RuleBook.Apply([.. all.Where(r => r.Coupon is null || r == own)],
            [.. items.Select(i => new RuleLine(variants[i.VariantId].Kind, variants[i.VariantId].ProductId, i.Quantity, i.UnitPrice, variants[i.VariantId].Unit != UnitOfMeasure.Piece))], moment, currency);
        if (own is not null && outcome.Applied.All(a => a.Rule != own))
        {
            problem = RuleErrors.CouponDoesNothing(own);
        }

        return ([.. items.Select((item, i) => item with { RuleDiscount = outcome.Discounts[i] })], outcome with { CouponProblem = problem });
    }

    /// <returns>The rule of the code, or why it does not count.</returns>
    private async Task<(ShopRule? Rule, Error? Problem)> FindAsync(IReadOnlyList<ShopRule> all, CouponAsk ask, RuleMoment moment, CancellationToken ct)
    {
        if (RuleCoupon.Read(ask.Code) is not { } code || all.FirstOrDefault(r => r.Coupon?.Code == code) is not { Coupon: { } coupon } rule)
        {
            return (null, RuleErrors.CouponUnknown);
        }

        if (!RuleBook.Counts(rule, moment))
        {
            return (null, RuleErrors.CouponNotNow);
        }

        if (ask.IsForReal && (coupon.MostUses is not null || coupon.MostPerCustomer is not null))
        {
            // Two people never get the last use. The next one waits here until this order is saved or refused.
            await unitOfWork.LockAsync($"coupon:{code}", ct);
        }

        var uses = db.Query<OrderRule>().Where(r => r.Code == code && db.Query<Order>().Any(o => o.Id == r.OrderId && o.Status != OrderStatus.Cancelled));
        if (coupon.MostUses is { } most && await uses.CountAsync(ct) >= most)
        {
            return (null, RuleErrors.CouponUsedUp);
        }

        if (coupon.MostPerCustomer is { } each)
        {
            if (ask.PhoneKey is not { } phone)
            {
                return ask.IsNamedLater ? (rule, null) : (null, RuleErrors.CouponNeedsCustomer);
            }

            var own = uses.Where(r => db.Query<OrderContact>().Any(c => c.OrderId == r.OrderId && c.PhoneKey == phone)
                || db.Query<Order>().Any(o => o.Id == r.OrderId && db.Query<Customer>().Any(c => c.Id == o.CustomerId && c.PhoneKey == phone)));
            if (await own.CountAsync(ct) >= each)
            {
                return (null, RuleErrors.CouponUsedByCustomer);
            }
        }

        return (rule, null);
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
        outcome.CouponProblem is { } problem ? problem
        : outcome.Refusal is { } refusal ? RuleErrors.Refused(refusal)
        : outcome.ToConfirm.FirstOrDefault(r => confirmed?.Contains(new ConfirmedRule(r.Key, r.Then.Text)) != true) is { } open ? RuleErrors.NotConfirmed(open) : Result.Success;
}

/// <summary>A code that a customer has.</summary>
/// <param name="PhoneKey">Whose code it is, if the shop knows.</param>
/// <param name="IsForReal">An order comes out of it, so nobody else may take the last use in the meantime. Needs a transaction.</param>
/// <param name="IsNamedLater">The customer looks at a cart and has not said who they are.</param>
public sealed record CouponAsk(string Code, string? PhoneKey, bool IsForReal = false, bool IsNamedLater = false)
{
    internal static CouponAsk? Of(string? code, string? phoneKey, bool isForReal = false, bool isNamedLater = false) =>
        string.IsNullOrWhiteSpace(code) ? null : new CouponAsk(code, phoneKey, isForReal, isNamedLater);

    /// <summary>What is not a code gets an answer later. This only keeps huge texts out.</summary>
    internal static void Check(InputChecks checks, string? code) => checks.That(code is null || code.Length <= 100, "code", "This is not a code.");
}

/// <param name="Text">What the person read and confirmed.</param>
public sealed record ConfirmedRule(string? Key, string? Text);

/// <param name="Do">What it does: percent, amount, cheapestFree, freeDelivery, refuse, confirm or remind.</param>
/// <param name="Amount">How much cheaper it makes the sale.</param>
public sealed record RuleResponse(string Key, string Name, string Do, decimal Amount, string? Text, string? Code = null)
{
    internal static IReadOnlyList<RuleResponse> From(RuleOutcome outcome) =>
        [.. outcome.Applied.Select(a => new RuleResponse(a.Rule.Key, a.Rule.Name, a.Rule.Then.Do.ToString(), a.Amount, a.Rule.Then.Text, a.Rule.Coupon?.Code))];
}
